using MongoDB.Bson;
using MongoDB.Driver;
using Microsoft.EntityFrameworkCore;
using MessagingApp.Api.Configuration;
using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using MessagingApp.Api.DTOs;

namespace MessagingApp.Api.Services;

public interface IMessageService
{
    Task<MessageDto> CreateMessageAsync(Guid senderId, SendMessageRequest request);
    Task<MessageDto> CreateSystemMessageAsync(Guid actorId, Guid conversationId, string systemMessageType, string content);
    Task<MessageDto> CreateScheduledMessageAsync(Guid senderId, SendMessageRequest request, DateTime scheduledAt);
    Task<List<MessageDto>> GetDueScheduledMessagesAsync(int batchSize = 50);
    Task<bool> PublishScheduledMessageAsync(string messageId);
    Task<bool> CanSendMessageAsync(Guid senderId, Guid conversationId);
    Task<bool> CanAccessConversationAsync(Guid userId, Guid conversationId);
    Task<List<MessageDto>> GetConversationMessagesAsync(Guid conversationId, Guid userId, int skip = 0, int limit = 50);
    Task<bool> UpdateMessageStatusAsync(string messageId, string status);
    // Null means refused: unknown or unpublished message, another conversation, or no access.
    Task<ReadReceiptResult?> MarkMessageReadAsync(string messageId, Guid conversationId, Guid userId);
    Task<ReadReceiptResult?> MarkMessagesReadAsync(IReadOnlyCollection<string> messageIds, Guid conversationId, Guid userId);
    Task<bool> MarkDeliveredAsync(string messageId, Guid userId);
    Task<bool> SetMessagePinnedAsync(string messageId, bool isPinned);
    Task<ReadReceiptResult?> TrackViewAsync(string messageId, Guid conversationId, Guid userId);
    Task<MessageDto?> GetLastMessageAsync(Guid conversationId);
    Task<List<MessageDto>> GetUnreadMessagesAsync(Guid conversationId, Guid userId);
    Task<List<MessageDto>> GetPendingMessagesForUserAsync(Guid userId);
    Task<MessageDto?> GetMessageByIdAsync(string messageId);
    Task<MessageDto?> EditMessageAsync(string messageId, Guid userId, string newContent);
    Task<bool> DeleteMessageAsync(string messageId, Guid userId, bool deleteForEveryone);
    Task<MessageDto?> AddReactionAsync(string messageId, Guid userId, string emoji);
    Task<MessageDto?> RemoveReactionAsync(string messageId, Guid userId, string emoji);
    Task<List<MessageDto>> SearchMessagesAsync(Guid conversationId, string query, int limit = 50, Guid? senderId = null, string? type = null);
}

// Outcome of an accepted read. Changed is false when the user had already viewed the messages;
// MayBroadcast is false when the reader has read receipts off or reads their own message (F-06).
public sealed record ReadReceiptResult(Guid ConversationId, bool Changed, bool MayBroadcast)
{
    public bool ShouldBroadcast => Changed && MayBroadcast;
}

public class MessageService : IMessageService
{
    public const int MaxReactionsPerUser = 10;

    private readonly MongoDbContext _mongoContext;
    private readonly MessagingDbContext _dbContext;
    private readonly IPushNotificationService _pushService;
    private readonly ILogger<MessageService> _logger;
    private readonly string _baseUrl;

    public MessageService(MongoDbContext mongoContext, MessagingDbContext dbContext, IPushNotificationService pushService, ILogger<MessageService> logger, IConfiguration? configuration = null)
    {
        _mongoContext = mongoContext;
        _dbContext = dbContext;
        _pushService = pushService;
        _logger = logger;
        // Same source as MediaService builds asset URLs from.
        _baseUrl = (configuration?[$"{DeploymentSettings.SectionName}:PublicBaseUrl"]
            ?? DeploymentSettings.DefaultPublicBaseUrl).TrimEnd('/');
    }

    public async Task<MessageDto> CreateMessageAsync(Guid senderId, SendMessageRequest request)
    {
        if (await FindStoredSendAsync(senderId, request) is { } stored)
        {
            return stored;
        }

        var message = await BuildMessageAsync(senderId, request);
        // Before the insert: once the message is stored, nothing may make this send look failed.
        var dto = await MapToMessageDtoAsync(message);
        try
        {
            await InsertAndDispatchAsync(message);
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            // Another attempt of the same send was stored after the lookup above.
            if (await FindStoredSendAsync(senderId, request) is { } winner)
            {
                return winner;
            }

            throw;
        }

        dto.Id = message.Id;
        return dto;
    }

    // The message an earlier attempt of this send stored, or null (ADR-0003).
    private async Task<MessageDto?> FindStoredSendAsync(Guid senderId, SendMessageRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.TempId))
        {
            return null;
        }

        var stored = await _mongoContext.Messages
            .Find(Builders<Message>.Filter.And(
                Builders<Message>.Filter.Eq(m => m.SenderId, senderId),
                Builders<Message>.Filter.Eq(m => m.TempId, request.TempId),
                // Without this condition MongoDB does not use the partial unique index.
                Builders<Message>.Filter.Type(m => m.TempId, BsonType.String)))
            .FirstOrDefaultAsync();

        if (stored == null)
        {
            return null;
        }

        if (stored.ConversationId != request.ConversationId)
        {
            throw new ArgumentException("The client message ID was already used in another conversation.", nameof(request.TempId));
        }

        var dto = await MapToMessageDtoAsync(stored);
        dto.IsRetry = true;
        return dto;
    }

    // Internal command: not reachable from model binding, so clients cannot forge system messages (F-04).
    public async Task<MessageDto> CreateSystemMessageAsync(Guid actorId, Guid conversationId, string systemMessageType, string content)
    {
        var message = await BuildMessageAsync(actorId, new SendMessageRequest
        {
            ConversationId = conversationId,
            Type = "system",
            Content = content,
        }, system: true);
        message.IsSystemMessage = true;
        message.SystemMessageType = systemMessageType;
        await InsertAndDispatchAsync(message);
        return await MapToMessageDtoAsync(message);
    }

    public async Task<MessageDto> CreateScheduledMessageAsync(Guid senderId, SendMessageRequest request, DateTime scheduledAt)
    {
        var message = await BuildMessageAsync(senderId, request);
        message.Status = "scheduled";
        message.ScheduledAt = scheduledAt;
        message.IsScheduled = true;

        await _mongoContext.Messages.InsertOneAsync(message);
        _logger.LogInformation("Scheduled message {MessageId} at {ScheduledAt} for conversation {ConversationId}",
            message.Id, scheduledAt, message.ConversationId);
        return await MapToMessageDtoAsync(message);
    }

    private async Task InsertAndDispatchAsync(Message message)
    {
        await _mongoContext.Messages.InsertOneAsync(message);

        _logger.LogInformation("Message created: {MessageId} in conversation {ConversationId}, type: {Type}",
            message.Id, message.ConversationId, message.Type);

        await DispatchPushNotificationsAsync(message);
    }

    // Builds a message from a send command. Sender, group, system and status fields are
    // derived on the server; client content, media and mentions are validated (F-04).
    private async Task<Message> BuildMessageAsync(Guid senderId, SendMessageRequest request, bool system = false)
    {
        if (!await CanSendMessageAsync(senderId, request.ConversationId))
        {
            throw new UnauthorizedAccessException("User cannot send messages to this conversation");
        }

        await ValidateReplyTargetAsync(request.ConversationId, request.ReplyToMessageId);

        // Forwards copy an existing message the sender can read, so its media belongs to someone else (T3.10).
        if (!system && !request.IsForwarded)
        {
            await ValidateClientContentAsync(senderId, request);
        }

        var groupId = await _dbContext.Groups
            .Where(g => g.ConversationId == request.ConversationId && !g.IsDeleted)
            .Select(g => (Guid?)g.Id)
            .FirstOrDefaultAsync();

        // shortcut: one membership query per distinct mention; the hub allows 100 mentions (F-13).
        var mentions = new List<Guid>();
        foreach (var mentionedId in request.Mentions.Distinct())
        {
            if (await CanAccessConversationAsync(mentionedId, request.ConversationId))
            {
                mentions.Add(mentionedId);
            }
        }

        var message = new Message
        {
            // A blank key must not make unrelated sends look like retries of each other.
            TempId = string.IsNullOrWhiteSpace(request.TempId) ? null : request.TempId,
            ConversationId = request.ConversationId,
            GroupId = groupId,
            SenderId = senderId,
            Content = request.Content,
            Type = request.Type,
            MediaUrl = request.MediaUrl,
            ThumbnailUrl = request.ThumbnailUrl,
            ReplyToMessageId = request.ReplyToMessageId,
            IsForwarded = request.IsForwarded,
            Mentions = mentions,
            Status = "sent",
            CreatedAt = DateTime.UtcNow
        };

        if (request.Metadata != null)
        {
            message.Metadata = new MessageMetadata
            {
                Duration = request.Metadata.Duration,
                Size = request.Metadata.Size,
                Width = request.Metadata.Width,
                Height = request.Metadata.Height,
                Waveform = request.Metadata.Waveform,
                FileName = request.Metadata.FileName,
                MimeType = request.Metadata.MimeType,
                AlbumId = request.Metadata.AlbumId,
                AlbumIndex = request.Metadata.AlbumIndex,
                AlbumTotal = request.Metadata.AlbumTotal
            };
        }

        return message;
    }

    private static readonly HashSet<string> AssetMessageTypes = new(StringComparer.Ordinal) { "image", "video", "voice", "file" };
    private const string AssetPathPrefix = "/api/media/assets/";
    private const string VideoPlaceholderPath = "/media/thumbnails/video_placeholder.svg";

    private async Task ValidateClientContentAsync(Guid senderId, SendMessageRequest request)
    {
        switch (request.Type)
        {
            case "text":
                if (!string.IsNullOrEmpty(request.MediaUrl) || !string.IsNullOrEmpty(request.ThumbnailUrl))
                {
                    throw new ArgumentException("Text messages cannot carry media.", nameof(request.MediaUrl));
                }
                return;

            case "gif":
                // GIFs come from the Giphy picker (GifsController); only Giphy HTTPS URLs are accepted.
                if (!Uri.TryCreate(request.MediaUrl, UriKind.Absolute, out var gifUri)
                    || gifUri.Scheme != Uri.UriSchemeHttps
                    || !(gifUri.Host == "giphy.com" || gifUri.Host.EndsWith(".giphy.com", StringComparison.Ordinal))
                    || !string.IsNullOrEmpty(request.ThumbnailUrl))
                {
                    throw new ArgumentException("GIF messages must use a Giphy URL.", nameof(request.MediaUrl));
                }
                return;

            case "sticker":
                if (string.IsNullOrEmpty(request.MediaUrl)
                    || !string.IsNullOrEmpty(request.ThumbnailUrl)
                    || !await _dbContext.Stickers.AnyAsync(s => s.ImageUrl == request.MediaUrl))
                {
                    throw new ArgumentException("Sticker messages must use a known sticker.", nameof(request.MediaUrl));
                }
                return;

            case var type when type != null && AssetMessageTypes.Contains(type):
                var assetId = ParseAssetId(request.MediaUrl, thumbnail: false);
                if (assetId == null
                    || !await _dbContext.MediaAssets.AnyAsync(a => a.Id == assetId && a.OwnerId == senderId))
                {
                    throw new ArgumentException("Media must be an asset uploaded by the sender.", nameof(request.MediaUrl));
                }

                string? thumbnailUrl = null;
                if (!string.IsNullOrEmpty(request.ThumbnailUrl))
                {
                    if (ParseAssetId(request.ThumbnailUrl, thumbnail: true) == assetId)
                    {
                        thumbnailUrl = $"{_baseUrl}{AssetPathPrefix}{assetId:D}/thumbnail";
                    }
                    else if (Uri.TryCreate(request.ThumbnailUrl, UriKind.RelativeOrAbsolute, out var thumbUri)
                             && PathOf(thumbUri) == VideoPlaceholderPath)
                    {
                        thumbnailUrl = $"{_baseUrl}{VideoPlaceholderPath}";
                    }
                    else
                    {
                        throw new ArgumentException("Thumbnail must belong to the same asset.", nameof(request.ThumbnailUrl));
                    }
                }

                // Only the path was checked, so store the server's canonical URLs: a client cannot point
                // recipients at another host by reusing an owned asset's path.
                request.MediaUrl = $"{_baseUrl}{AssetPathPrefix}{assetId:D}";
                request.ThumbnailUrl = thumbnailUrl;
                return;

            default:
                throw new ArgumentException("Unknown message type.", nameof(request.Type));
        }
    }

    // MediaService builds asset URLs as {PublicBaseUrl}/api/media/assets/{id}[/thumbnail]; the host is
    // configuration, so only the path is compared.
    private static Guid? ParseAssetId(string? url, bool thumbnail)
    {
        if (string.IsNullOrEmpty(url) || !Uri.TryCreate(url, UriKind.RelativeOrAbsolute, out var uri))
        {
            return null;
        }

        var path = PathOf(uri);
        if (!path.StartsWith(AssetPathPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var rest = path[AssetPathPrefix.Length..];
        if (thumbnail)
        {
            if (!rest.EndsWith("/thumbnail", StringComparison.Ordinal)) return null;
            rest = rest[..^"/thumbnail".Length];
        }

        return Guid.TryParseExact(rest, "D", out var id) ? id : null;
    }

    private static string PathOf(Uri uri)
    {
        if (uri.IsAbsoluteUri)
        {
            return uri.AbsolutePath;
        }

        var text = uri.OriginalString;
        var cut = text.IndexOfAny(new[] { '?', '#' });
        return cut < 0 ? text : text[..cut];
    }

    public async Task<List<MessageDto>> GetDueScheduledMessagesAsync(int batchSize = 50)
    {
        var filter = Builders<Message>.Filter.And(
            Builders<Message>.Filter.Eq(m => m.IsScheduled, true),
            Builders<Message>.Filter.Lte(m => m.ScheduledAt, DateTime.UtcNow));

        var due = await _mongoContext.Messages.Find(filter)
            .SortBy(m => m.ScheduledAt)
            .Limit(batchSize)
            .ToListAsync();

        var dtos = new List<MessageDto>();
        foreach (var m in due) dtos.Add(await MapToMessageDtoAsync(m));
        return dtos;
    }

    public async Task<bool> PublishScheduledMessageAsync(string messageId)
    {
        var filter = Builders<Message>.Filter.And(
            Builders<Message>.Filter.Eq(m => m.Id, messageId),
            Builders<Message>.Filter.Eq(m => m.IsScheduled, true));
        // Before the update: once the post is published, a failed read must not stop its broadcast.
        var message = await _mongoContext.Messages.Find(filter).FirstOrDefaultAsync();
        if (message == null) return false;

        // D-49, D-56: the author must still be allowed to post, as in ChannelService.CreatePostAsync.
        // A canceled post stays hidden (IsScheduled); without a date it is never due again.
        if (!await _dbContext.UserGroups.AnyAsync(ug =>
                ug.Group.ConversationId == message.ConversationId && ug.UserId == message.SenderId
                && !ug.IsBanned && ug.IsApproved && (ug.Role == "Owner" || ug.Role == "Admin")))
        {
            await _mongoContext.Messages.UpdateOneAsync(filter, Builders<Message>.Update
                .Set(m => m.ScheduledAt, null)
                .Set(m => m.Status, "canceled"));
            _logger.LogInformation("Scheduled message {MessageId} due at {ScheduledAt} canceled: its author may no longer post",
                message.Id, message.ScheduledAt);
            return false;
        }

        var update = Builders<Message>.Update
            .Set(m => m.IsScheduled, false)
            .Set(m => m.Status, "sent")
            .Set(m => m.CreatedAt, DateTime.UtcNow);
        var result = await _mongoContext.Messages.UpdateOneAsync(filter, update);
        if (result.ModifiedCount == 0) return false;

        message.IsScheduled = false;
        await DispatchPushNotificationsAsync(message);
        return true;
    }

    public async Task<bool> CanAccessConversationAsync(Guid userId, Guid conversationId)
    {
        var conversation = await _dbContext.Conversations
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == conversationId);

        if (conversation == null)
        {
            return false;
        }

        if (conversation.Type is "Group" or "Channel")
        {
            var group = await _dbContext.Groups
                .AsNoTracking()
                .FirstOrDefaultAsync(g => g.ConversationId == conversationId && !g.IsDeleted);

            if (group == null)
            {
                return false;
            }

            var membership = await _dbContext.UserGroups
                .AsNoTracking()
                .FirstOrDefaultAsync(ug => ug.GroupId == group.Id && ug.UserId == userId);

            // A ban also overrides a channel subscription (F-35).
            if (membership?.IsBanned == true)
            {
                return false;
            }

            return membership?.IsApproved == true
                || (conversation.Type == "Channel"
                    && await _dbContext.UserChannels.AnyAsync(uc => uc.ChannelId == group.Id && uc.UserId == userId));
        }

        return await _dbContext.UserConversations.AnyAsync(uc => uc.ConversationId == conversationId && uc.UserId == userId);
    }

    public async Task<bool> CanSendMessageAsync(Guid senderId, Guid conversationId)
    {
        var conversation = await _dbContext.Conversations
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == conversationId);

        if (conversation == null)
        {
            return false;
        }

        if (conversation.Type == "OneToOne")
        {
            return await _dbContext.UserConversations.AnyAsync(uc => uc.ConversationId == conversationId && uc.UserId == senderId);
        }

        var group = await _dbContext.Groups
            .Include(g => g.Settings)
            .Include(g => g.UserGroups)
            .FirstOrDefaultAsync(g => g.ConversationId == conversationId && !g.IsDeleted);

        if (group == null)
        {
            return false;
        }

        var member = group.UserGroups.FirstOrDefault(ug => ug.UserId == senderId && !ug.IsBanned && ug.IsApproved);
        if (member == null)
        {
            return false;
        }

        var isElevated = member.Role is "Owner" or "Admin";

        if (conversation.Type == "Channel")
        {
            return isElevated;
        }

        if (member.MutedUntil == null)
        {
            return group.Settings?.WhoCanSendMessage != "OnlyAdmins" || isElevated;
        }

        if (member.MutedUntil > DateTime.UtcNow)
        {
            return false;
        }

        return group.Settings?.WhoCanSendMessage != "OnlyAdmins" || isElevated;
    }

    public async Task<List<MessageDto>> GetConversationMessagesAsync(Guid conversationId, Guid userId, int skip = 0, int limit = 50)
    {
        if (!await CanAccessConversationAsync(userId, conversationId))
        {
            return new List<MessageDto>();
        }

        // Filter out messages deleted for the current user
        var filter = Builders<Message>.Filter.And(
            Builders<Message>.Filter.Eq(m => m.ConversationId, conversationId),
            Builders<Message>.Filter.Eq(m => m.IsScheduled, false),
            Builders<Message>.Filter.Not(
                Builders<Message>.Filter.AnyEq(m => m.DeletedForUsers, userId)
            )
        );
        var sort = Builders<Message>.Sort.Descending(m => m.CreatedAt);

        var messages = await _mongoContext.Messages
            .Find(filter)
            .Sort(sort)
            .Skip(skip)
            .Limit(limit)
            .ToListAsync();

        // Reverse to get chronological order
        messages.Reverse();

        var dtos = new List<MessageDto>();
        foreach (var m in messages)
        {
            dtos.Add(await MapToMessageDtoAsync(m));
        }

        return dtos;
    }

    public async Task<bool> UpdateMessageStatusAsync(string messageId, string status)
    {
        var filter = Builders<Message>.Filter.And(
            Builders<Message>.Filter.Eq(m => m.Id, messageId),
            Builders<Message>.Filter.Eq(m => m.IsScheduled, false));
        var update = Builders<Message>.Update.Set(m => m.Status, status);

        if (status == "read")
        {
            update = update.Set(m => m.ReadAt, DateTime.UtcNow);
        }
        else
        {
            // A late delivery must not undo a read from another device.
            filter &= Builders<Message>.Filter.Ne(m => m.Status, "read");
        }

        var result = await _mongoContext.Messages.UpdateOneAsync(filter, update);

        _logger.LogInformation("Message status updated: {MessageId} to {Status}", messageId, status);

        return result.ModifiedCount > 0;
    }

    public async Task<ReadReceiptResult?> MarkMessageReadAsync(string messageId, Guid conversationId, Guid userId)
    {
        var message = await FindViewableMessageAsync(messageId, conversationId, userId);
        if (message == null)
        {
            return null;
        }

        if (message.SenderId == userId)
        {
            // Senders are listed as viewers of their own message, but that is not a receipt.
            await _mongoContext.Messages.UpdateOneAsync(
                Builders<Message>.Filter.Eq(m => m.Id, messageId),
                Builders<Message>.Update.AddToSet(m => m.ViewedBy, userId));
            return new ReadReceiptResult(message.ConversationId, Changed: false, MayBroadcast: false);
        }

        return await RecordViewsAsync(new[] { messageId }, message.ConversationId, userId, markRead: true);
    }

    public async Task<ReadReceiptResult?> MarkMessagesReadAsync(IReadOnlyCollection<string> messageIds, Guid conversationId, Guid userId)
    {
        if (!await CanAccessConversationAsync(userId, conversationId))
        {
            return null;
        }

        return await RecordViewsAsync(messageIds, conversationId, userId, markRead: true);
    }

    // The stored message decides the conversation; an ID pair that does not match is refused (F-06).
    private async Task<Message?> FindViewableMessageAsync(string messageId, Guid conversationId, Guid userId)
    {
        var message = await _mongoContext.Messages.Find(Builders<Message>.Filter.Eq(m => m.Id, messageId)).FirstOrDefaultAsync();
        return MessageVisibilityRules.IsPublished(message)
            && message!.ConversationId == conversationId
            && await CanAccessConversationAsync(userId, conversationId)
                ? message
                : null;
    }

    // ViewedBy is the per-user read state. A reader with read receipts off is recorded there, so
    // their own unread state is right, but the global Status stays and nothing may be broadcast.
    // Messages already viewed are filtered out in the update itself, so when several devices read
    // at the same time a view counts once and only one of them reports a change.
    private async Task<ReadReceiptResult> RecordViewsAsync(IReadOnlyCollection<string> messageIds, Guid conversationId, Guid userId, bool markRead)
    {
        var showsReceipts = await _dbContext.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.ShowReadReceipts)
            .FirstOrDefaultAsync();

        var filter = Builders<Message>.Filter.And(
            Builders<Message>.Filter.In(m => m.Id, messageIds),
            Builders<Message>.Filter.Eq(m => m.ConversationId, conversationId),
            Builders<Message>.Filter.Ne(m => m.SenderId, userId),
            Builders<Message>.Filter.Eq(m => m.IsScheduled, false),
            Builders<Message>.Filter.Not(
                Builders<Message>.Filter.AnyEq(m => m.ViewedBy, userId)));

        var update = Builders<Message>.Update
            .AddToSet(m => m.ViewedBy, userId)
            .Inc(m => m.ViewCount, 1);
        if (markRead && showsReceipts)
        {
            update = update
                .Set(m => m.Status, "read")
                .Set(m => m.ReadAt, DateTime.UtcNow);
        }

        var result = await _mongoContext.Messages.UpdateManyAsync(filter, update);
        return new ReadReceiptResult(conversationId, result.ModifiedCount > 0, showsReceipts);
    }

    public async Task<bool> SetMessagePinnedAsync(string messageId, bool isPinned)
    {
        var filter = Builders<Message>.Filter.And(
            Builders<Message>.Filter.Eq(m => m.Id, messageId),
            Builders<Message>.Filter.Eq(m => m.IsScheduled, false));
        var result = await _mongoContext.Messages.UpdateOneAsync(
            filter,
            Builders<Message>.Update.Set(m => m.IsPinned, isPinned));

        return result.ModifiedCount > 0;
    }

    public async Task<bool> MarkDeliveredAsync(string messageId, Guid userId)
    {
        var filter = Builders<Message>.Filter.Eq(m => m.Id, messageId);
        var message = await _mongoContext.Messages.Find(filter).FirstOrDefaultAsync();
        if (!MessageVisibilityRules.IsPublished(message) || message!.SenderId == userId)
        {
            return false;
        }

        if (message.DeliveredTo?.Contains(userId) == true)
        {
            return false;
        }

        // Track per-user delivery so OnConnectedAsync can reliably detect which
        // messages this user has not yet received (e.g. group messages where the
        // global Status was already flipped to "delivered" by another recipient).
        var update = Builders<Message>.Update.AddToSet(m => m.DeliveredTo, userId);
        var result = await _mongoContext.Messages.UpdateOneAsync(filter, update);
        return result.ModifiedCount > 0;
    }

    public async Task<ReadReceiptResult?> TrackViewAsync(string messageId, Guid conversationId, Guid userId)
    {
        var message = await FindViewableMessageAsync(messageId, conversationId, userId);
        if (message == null || message.SenderId == userId)
        {
            return null;
        }

        return await RecordViewsAsync(new[] { messageId }, message.ConversationId, userId, markRead: false);
    }

    public async Task<MessageDto?> GetLastMessageAsync(Guid conversationId)
    {
        var filter = Builders<Message>.Filter.And(
            Builders<Message>.Filter.Eq(m => m.ConversationId, conversationId),
            Builders<Message>.Filter.Eq(m => m.IsDeletedForEveryone, false),
            Builders<Message>.Filter.Eq(m => m.IsScheduled, false)
        );
        var sort = Builders<Message>.Sort.Descending(m => m.CreatedAt);

        var message = await _mongoContext.Messages
            .Find(filter)
            .Sort(sort)
            .Limit(1)
            .FirstOrDefaultAsync();

        if (message == null)
        {
            return null;
        }

        return await MapToMessageDtoAsync(message);
    }

    public async Task<List<MessageDto>> GetUnreadMessagesAsync(Guid conversationId, Guid userId)
    {
        if (!await CanAccessConversationAsync(userId, conversationId))
        {
            return new List<MessageDto>();
        }

        var filters = new List<FilterDefinition<Message>>
        {
            Builders<Message>.Filter.Eq(m => m.ConversationId, conversationId),
            Builders<Message>.Filter.Ne(m => m.SenderId, userId),
            Builders<Message>.Filter.Eq(m => m.IsScheduled, false),
            Builders<Message>.Filter.Not(
                Builders<Message>.Filter.AnyEq(m => m.ViewedBy, userId))
        };

        var isOneToOne = await _dbContext.Conversations
            .AnyAsync(c => c.Id == conversationId && c.Type == "OneToOne");
        if (isOneToOne)
        {
            // Only the one recipient can set this status; it covers messages read before ViewedBy existed.
            filters.Add(Builders<Message>.Filter.Ne(m => m.Status, "read"));
        }
        else
        {
            // History from before the user joined was never unread for them.
            var joinedAt = await _dbContext.UserConversations
                .Where(uc => uc.ConversationId == conversationId && uc.UserId == userId)
                .Select(uc => uc.JoinedAt)
                .FirstOrDefaultAsync();
            filters.Add(Builders<Message>.Filter.Gte(m => m.CreatedAt, DateTime.SpecifyKind(joinedAt, DateTimeKind.Utc)));
        }

        // Newest first and bounded, like GetPendingMessagesForUserAsync.
        var messages = await _mongoContext.Messages
            .Find(Builders<Message>.Filter.And(filters))
            .SortByDescending(m => m.CreatedAt)
            .Limit(500)
            .ToListAsync();
        messages.Reverse();

        var dtos = new List<MessageDto>();
        foreach (var m in messages)
        {
            dtos.Add(await MapToMessageDtoAsync(m));
        }

        return dtos;
    }

    public async Task<List<MessageDto>> GetPendingMessagesForUserAsync(Guid userId)
    {
        var conversationIds = await _dbContext.ActiveUserConversations
            .Where(uc => uc.UserId == userId)
            .Select(uc => uc.ConversationId)
            .ToListAsync();

        if (conversationIds.Count == 0)
        {
            return new List<MessageDto>();
        }

        // Treat a message as "pending delivery" for this user when:
        //   - it belongs to one of their conversations,
        //   - they did not author it,
        //   - they are not yet recorded in DeliveredTo,
        //   - they have not already viewed it (covers messages that were marked
        //     read on another device/session in case DeliveredTo was missed),
        //   - the message is not deleted-for-everyone or deleted for this user.
        // This works correctly for groups too, where the global Status field is
        // shared across all recipients (so a "delivered" status to one member
        // would otherwise hide the message from a still-offline member).
        var floor = DateTime.UtcNow.AddDays(-30);
        var filter = Builders<Message>.Filter.And(
            Builders<Message>.Filter.In(m => m.ConversationId, conversationIds),
            Builders<Message>.Filter.Ne(m => m.SenderId, userId),
            Builders<Message>.Filter.Gte(m => m.CreatedAt, floor),
            Builders<Message>.Filter.Eq(m => m.IsDeletedForEveryone, false),
            Builders<Message>.Filter.Eq(m => m.IsScheduled, false),
            Builders<Message>.Filter.Not(
                Builders<Message>.Filter.AnyEq(m => m.DeletedForUsers, userId)
            ),
            Builders<Message>.Filter.Not(
                Builders<Message>.Filter.AnyEq(m => m.DeliveredTo, userId)
            ),
            Builders<Message>.Filter.Not(
                Builders<Message>.Filter.AnyEq(m => m.ViewedBy, userId)
            )
        );

        var messages = await _mongoContext.Messages
            .Find(filter)
            .SortBy(m => m.CreatedAt)
            .Limit(500)
            .ToListAsync();

        _logger.LogInformation("Found {Count} pending messages for user {UserId}", 
            messages.Count, userId);

        var dtos = new List<MessageDto>();
        foreach (var m in messages)
        {
            dtos.Add(await MapToMessageDtoAsync(m));
        }

        return dtos;
    }

    public async Task<MessageDto?> GetMessageByIdAsync(string messageId)
    {
        var filter = Builders<Message>.Filter.And(
            Builders<Message>.Filter.Eq(m => m.Id, messageId),
            Builders<Message>.Filter.Eq(m => m.IsScheduled, false));
        var message = await _mongoContext.Messages.Find(filter).FirstOrDefaultAsync();

        if (!MessageVisibilityRules.IsPublished(message)) return null;

        return await MapToMessageDtoAsync(message);
    }

    public async Task<MessageDto?> EditMessageAsync(string messageId, Guid userId, string newContent)
    {
        var filter = Builders<Message>.Filter.And(
            Builders<Message>.Filter.Eq(m => m.Id, messageId),
            Builders<Message>.Filter.Eq(m => m.SenderId, userId),
            Builders<Message>.Filter.Eq(m => m.Type, "text") // Only text messages can be edited
        );

        var message = await _mongoContext.Messages.Find(filter).FirstOrDefaultAsync();

        if (!MessageVisibilityRules.IsPublished(message)) return null;

        if (!await CanAccessConversationAsync(userId, message.ConversationId)) return null;

        // Check if within 15 minutes
        if (DateTime.UtcNow - message.CreatedAt > TimeSpan.FromMinutes(15))
        {
            _logger.LogWarning("Cannot edit message {MessageId} - past 15 minute window", messageId);
            return null;
        }

        var update = Builders<Message>.Update
            .Set(m => m.Content, newContent)
            .Set(m => m.IsEdited, true)
            .Set(m => m.EditedAt, DateTime.UtcNow);

        await _mongoContext.Messages.UpdateOneAsync(filter, update);

        message.Content = newContent;
        message.IsEdited = true;
        message.EditedAt = DateTime.UtcNow;

        _logger.LogInformation("Message edited: {MessageId}", messageId);

        return await MapToMessageDtoAsync(message);
    }

    public async Task<bool> DeleteMessageAsync(string messageId, Guid userId, bool deleteForEveryone)
    {
        var filter = Builders<Message>.Filter.Eq(m => m.Id, messageId);
        var message = await _mongoContext.Messages.Find(filter).FirstOrDefaultAsync();

        if (!MessageVisibilityRules.IsPublished(message)) return false;

        if (!await CanAccessConversationAsync(userId, message.ConversationId)) return false;

        if (deleteForEveryone)
        {
            // Only sender can delete for everyone, and only within 1 hour
            if (message.SenderId != userId) return false;
            if (DateTime.UtcNow - message.CreatedAt > TimeSpan.FromHours(1)) return false;

            var update = Builders<Message>.Update
                .Set(m => m.IsDeletedForEveryone, true)
                .Set(m => m.Content, null)
                .Set(m => m.MediaUrl, null);

            await _mongoContext.Messages.UpdateOneAsync(filter, update);
            _logger.LogInformation("Message {MessageId} deleted for everyone", messageId);
        }
        else
        {
            // Delete for current user only
            var update = Builders<Message>.Update.AddToSet(m => m.DeletedForUsers, userId);
            await _mongoContext.Messages.UpdateOneAsync(filter, update);
            _logger.LogInformation("Message {MessageId} deleted for user {UserId}", messageId, userId);
        }

        return true;
    }

    public async Task<MessageDto?> AddReactionAsync(string messageId, Guid userId, string emoji)
    {
        var filter = Builders<Message>.Filter.Eq(m => m.Id, messageId);
        var message = await _mongoContext.Messages.Find(filter).FirstOrDefaultAsync();

        if (!MessageVisibilityRules.IsPublished(message)) return null;

        if (!await CanAccessConversationAsync(userId, message.ConversationId)) return null;

        // Each write changes one reaction in the stored array, so users do not overwrite each other (F-15).
        var own = message.Reactions?.Where(r => r.UserId == userId).ToList() ?? [];
        if (own.Any(r => r.Emoji == emoji))
        {
            // Toggle behavior.
            await PullReactionAsync(filter, userId, emoji);
        }
        else if (own.Count >= MaxReactionsPerUser)
        {
            // shortcut: the limit is checked on the copy read above, so parallel calls of one user can pass it by a few.
            return await MapToMessageDtoAsync(message);
        }
        else
        {
            var notThereYet = Builders<Message>.Filter.Not(
                Builders<Message>.Filter.ElemMatch(m => m.Reactions, OwnReaction(userId, emoji)));
            await _mongoContext.Messages.UpdateOneAsync(
                Builders<Message>.Filter.And(filter, notThereYet),
                Builders<Message>.Update.Push(m => m.Reactions, new MessageReaction
                {
                    UserId = userId,
                    Emoji = emoji,
                    CreatedAt = DateTime.UtcNow
                }));
        }

        _logger.LogInformation("Reaction {Emoji} added to message {MessageId} by user {UserId}", 
            emoji, messageId, userId);

        // Read again: the answer includes what others changed meanwhile.
        return await MapToMessageDtoAsync(await _mongoContext.Messages.Find(filter).FirstAsync());
    }

    public async Task<MessageDto?> RemoveReactionAsync(string messageId, Guid userId, string emoji)
    {
        var filter = Builders<Message>.Filter.Eq(m => m.Id, messageId);
        var message = await _mongoContext.Messages.Find(filter).FirstOrDefaultAsync();

        if (!MessageVisibilityRules.IsPublished(message)) return null;

        if (!await CanAccessConversationAsync(userId, message.ConversationId)) return null;

        await PullReactionAsync(filter, userId, emoji);

        _logger.LogInformation("Reaction {Emoji} removed from message {MessageId} by user {UserId}", 
            emoji, messageId, userId);

        // Read again: the answer includes what others changed meanwhile.
        return await MapToMessageDtoAsync(await _mongoContext.Messages.Find(filter).FirstAsync());
    }

    private Task PullReactionAsync(FilterDefinition<Message> message, Guid userId, string emoji)
        => _mongoContext.Messages.UpdateOneAsync(
            message, Builders<Message>.Update.PullFilter(m => m.Reactions, OwnReaction(userId, emoji)));

    private static FilterDefinition<MessageReaction> OwnReaction(Guid userId, string emoji)
        => Builders<MessageReaction>.Filter.And(
            Builders<MessageReaction>.Filter.Eq(r => r.UserId, userId),
            Builders<MessageReaction>.Filter.Eq(r => r.Emoji, emoji));

    public async Task<List<MessageDto>> SearchMessagesAsync(Guid conversationId, string query, int limit = 50, Guid? senderId = null, string? type = null)
    {
        var safeLimit = Math.Clamp(limit, 1, 100);

        // Regex is retained as a safe fallback for local/dev MongoDB setups where text index may not be ready yet.
        var filters = new List<FilterDefinition<Message>>
        {
            Builders<Message>.Filter.Eq(m => m.ConversationId, conversationId),
            Builders<Message>.Filter.Eq(m => m.IsDeletedForEveryone, false),
            Builders<Message>.Filter.Eq(m => m.IsScheduled, false)
        };

        if (!string.IsNullOrWhiteSpace(query))
        {
            filters.Add(Builders<Message>.Filter.Regex(m => m.Content, new MongoDB.Bson.BsonRegularExpression(System.Text.RegularExpressions.Regex.Escape(query.Trim()), "i")));
        }

        if (senderId.HasValue)
        {
            filters.Add(Builders<Message>.Filter.Eq(m => m.SenderId, senderId.Value));
        }

        if (!string.IsNullOrWhiteSpace(type))
        {
            filters.Add(Builders<Message>.Filter.Eq(m => m.Type, type));
        }

        var filter = Builders<Message>.Filter.And(filters);
        var sort = Builders<Message>.Sort.Descending(m => m.CreatedAt);

        var messages = await _mongoContext.Messages
            .Find(filter)
            .Sort(sort)
            .Limit(safeLimit)
            .ToListAsync();

        var dtos = new List<MessageDto>();
        foreach (var m in messages)
        {
            dtos.Add(await MapToMessageDtoAsync(m));
        }

        return dtos;
    }

    private async Task<MessageDto> MapToMessageDtoAsync(Message m)
    {
        var sender = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == m.SenderId)
            .Select(u => new { u.DisplayName, u.AvatarUrl })
            .FirstOrDefaultAsync();

        var reactions = m.Reactions ?? new List<MessageReaction>();
        var reactionUserIds = reactions.Select(r => r.UserId).Distinct().ToList();
        var reactionUsers = reactionUserIds.Count == 0
            ? new Dictionary<Guid, (string DisplayName, string? AvatarUrl)>()
            : (await _dbContext.Users
                .AsNoTracking()
                .Where(u => reactionUserIds.Contains(u.Id))
                .Select(u => new { u.Id, u.DisplayName, u.AvatarUrl })
                .ToListAsync())
                .ToDictionary(u => u.Id, u => (u.DisplayName, u.AvatarUrl));

        // Viewers with read receipts off are not shown to anyone (F-06).
        var viewers = m.ViewedBy ?? new List<Guid>();
        var hiddenViewers = viewers.Count == 0
            ? new List<Guid>()
            : await _dbContext.Users
                .AsNoTracking()
                .Where(u => !u.ShowReadReceipts && EF.Parameter(viewers).Contains(u.Id))
                .Select(u => u.Id)
                .ToListAsync();

        var dto = new MessageDto
        {
            Id = m.Id,
            TempId = m.TempId,
            ConversationId = m.ConversationId,
            GroupId = m.GroupId,
            SenderId = m.SenderId,
            SenderDisplayName = sender?.DisplayName,
            SenderAvatarUrl = sender?.AvatarUrl,
            Content = m.IsDeletedForEveryone ? "This message was deleted" : m.Content,
            Type = m.Type,
            MediaUrl = m.IsDeletedForEveryone ? null : m.MediaUrl,
            ThumbnailUrl = m.IsDeletedForEveryone ? null : m.ThumbnailUrl,
            ReplyToMessageId = m.ReplyToMessageId,
            Status = m.Status,
            IsEdited = m.IsEdited,
            EditedAt = m.EditedAt,
            IsForwarded = m.IsForwarded,
            Mentions = m.Mentions ?? new List<Guid>(),
            IsPinned = m.IsPinned,
            IsSystemMessage = m.IsSystemMessage,
            SystemMessageType = m.SystemMessageType,
            // In a one-to-one chat the count alone would tell that the other person read it.
            ViewCount = m.GroupId == null ? Math.Max(0, m.ViewCount - hiddenViewers.Count(id => id != m.SenderId)) : m.ViewCount,
            ViewedBy = viewers.Except(hiddenViewers).ToList(),
            IsDeletedForEveryone = m.IsDeletedForEveryone,
            CreatedAt = m.CreatedAt,
            ScheduledAt = m.ScheduledAt,
            IsScheduled = m.IsScheduled,
            ReadAt = m.ReadAt,
            Reactions = reactions.Select(r => new MessageReactionDto
            {
                UserId = r.UserId,
                UserDisplayName = reactionUsers.TryGetValue(r.UserId, out var reactionUser) ? reactionUser.DisplayName : null,
                UserAvatarUrl = reactionUsers.TryGetValue(r.UserId, out reactionUser) ? reactionUser.AvatarUrl : null,
                Emoji = r.Emoji,
                CreatedAt = r.CreatedAt
            }).ToList()
        };

        if (m.Metadata != null)
        {
            dto.Metadata = new MessageMetadataDto
            {
                Duration = m.Metadata.Duration,
                Size = m.Metadata.Size,
                Width = m.Metadata.Width,
                Height = m.Metadata.Height,
                Waveform = m.Metadata.Waveform,
                FileName = m.Metadata.FileName,
                MimeType = m.Metadata.MimeType,
                AlbumId = m.Metadata.AlbumId,
                AlbumIndex = m.Metadata.AlbumIndex,
                AlbumTotal = m.Metadata.AlbumTotal
            };
        }

        // Get reply-to message if exists
        if (!string.IsNullOrEmpty(m.ReplyToMessageId))
        {
            var replyFilter = Builders<Message>.Filter.And(
                Builders<Message>.Filter.Eq(x => x.Id, m.ReplyToMessageId),
                Builders<Message>.Filter.Eq(x => x.ConversationId, m.ConversationId),
                Builders<Message>.Filter.Eq(x => x.IsScheduled, false));
            var replyTo = await _mongoContext.Messages
                .Find(replyFilter)
                .FirstOrDefaultAsync();

            if (replyTo != null)
            {
                dto.ReplyToMessage = new MessageDto
                {
                    Id = replyTo.Id,
                    ConversationId = replyTo.ConversationId,
                    SenderId = replyTo.SenderId,
                    Content = replyTo.IsDeletedForEveryone ? "This message was deleted" : replyTo.Content,
                    Type = replyTo.Type,
                    MediaUrl = replyTo.IsDeletedForEveryone ? null : replyTo.MediaUrl,
                    ThumbnailUrl = replyTo.IsDeletedForEveryone ? null : replyTo.ThumbnailUrl,
                    CreatedAt = replyTo.CreatedAt
                };
            }
        }

        return dto;
    }

    private async Task ValidateReplyTargetAsync(Guid conversationId, string? replyToMessageId)
    {
        if (string.IsNullOrWhiteSpace(replyToMessageId))
        {
            return;
        }

        var target = await _mongoContext.Messages
            .Find(Builders<Message>.Filter.Eq(m => m.Id, replyToMessageId))
            .FirstOrDefaultAsync();

        if (!MessageReferenceRules.IsValidReply(conversationId, target))
        {
            throw new ArgumentException(
                "Reply target must be a published message in the same conversation.",
                nameof(replyToMessageId));
        }
    }

    /// <summary>
    /// Sends push notifications to recipients of a newly-created message,
    /// honoring per-user notification level (All / MentionOnly / None) and
    /// muted-until timestamps. Aggregation/debounce is handled inside the
    /// push provider.
    /// </summary>
    private async Task DispatchPushNotificationsAsync(Message message)
    {
        try
        {
            if (message.IsScheduled || message.IsSystemMessage) return;

            var conversation = await _dbContext.Conversations
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == message.ConversationId);
            if (conversation == null) return;

            var sender = await _dbContext.Users
                .AsNoTracking()
                .Where(u => u.Id == message.SenderId)
                .Select(u => new { u.DisplayName, u.AvatarUrl })
                .FirstOrDefaultAsync();
            var senderName = sender?.DisplayName ?? "Someone";

            var preview = MessagePreview.Build(message);

            List<Guid> recipients;
            string title;

            if (conversation.Type == "OneToOne")
            {
                recipients = await _dbContext.UserConversations
                    .AsNoTracking()
                    .Where(uc => uc.ConversationId == message.ConversationId && uc.UserId != message.SenderId)
                    .Select(uc => uc.UserId)
                    .ToListAsync();
                title = senderName;
            }
            else if (conversation.Type is "Group" or "Channel")
            {
                var group = await _dbContext.Groups
                    .AsNoTracking()
                    .FirstOrDefaultAsync(g => g.ConversationId == message.ConversationId && !g.IsDeleted);
                if (group == null) return;

                title = $"{senderName} · {group.Name}";

                var now = DateTime.UtcNow;
                var settings = await _dbContext.UserGroups
                    .AsNoTracking()
                    .Where(ug => ug.GroupId == group.Id && ug.UserId != message.SenderId && !ug.IsBanned && ug.IsApproved)
                    .Select(ug => new { ug.UserId, Level = ug.NotificationLevel, ug.MutedUntil })
                    .ToListAsync();

                if (conversation.Type == "Channel")
                {
                    settings.AddRange(await _dbContext.UserChannels
                        .AsNoTracking()
                        .Where(uc => uc.ChannelId == group.Id && uc.UserId != message.SenderId
                            && !_dbContext.UserGroups.Any(ug => ug.GroupId == group.Id && ug.UserId == uc.UserId && ug.IsBanned))
                        .Select(uc => new { uc.UserId, Level = uc.NotificationSetting, uc.MutedUntil })
                        .ToListAsync());

                    // Removing a member leaves a subscription row, and unsubscribing left a member row before D-58;
                    // both took the conversation row away.
                    var inChannel = (await _dbContext.UserConversations
                        .AsNoTracking()
                        .Where(uc => uc.ConversationId == message.ConversationId)
                        .Select(uc => uc.UserId)
                        .ToListAsync()).ToHashSet();
                    settings.RemoveAll(s => !inChannel.Contains(s.UserId));
                }

                var mentions = message.Mentions ?? new List<Guid>();

                // A user with a member row and a subscription is notified only if both settings allow it.
                recipients = settings
                    .GroupBy(s => s.UserId)
                    .Where(rows => rows.All(s => (s.MutedUntil == null || s.MutedUntil < now) && s.Level switch
                    {
                        "None" => false,
                        "MentionOnly" => mentions.Contains(s.UserId),
                        _ => true,
                    }))
                    .Select(rows => rows.Key)
                    .ToList();
            }
            else
            {
                return;
            }

            if (recipients.Count == 0) return;

            await _pushService.SendToUsersAsync(recipients, new PushNotificationPayload
            {
                Title = title,
                Body = preview,
                ConversationId = message.ConversationId,
                GroupId = message.GroupId,
                MessageId = message.Id,
                AvatarUrl = sender?.AvatarUrl,
                Tag = $"conv:{message.ConversationId}",
            });
        }
        catch (Exception ex)
        {
            // Push delivery is best-effort; never block message creation.
            _logger.LogWarning(ex, "Push dispatch failed for message {MessageId}", message.Id);
        }
    }

}
