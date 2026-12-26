using Microsoft.EntityFrameworkCore;
using MessagingApp.Api.Data;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Models;

namespace MessagingApp.Api.Services;

public class ChannelService : IChannelService
{
    private readonly MessagingDbContext _dbContext;
    private readonly IMessageService _messageService;
    private readonly ConversationGroupEvictor _evictor;
    private readonly ILogger<ChannelService> _logger;

    public ChannelService(MessagingDbContext dbContext, IMessageService messageService, ConversationGroupEvictor evictor, ILogger<ChannelService> logger)
    {
        _dbContext = dbContext;
        _messageService = messageService;
        _evictor = evictor;
        _logger = logger;
    }

    public async Task<ChannelDto?> CreateChannelAsync(Guid currentUserId, CreateChannelRequest request)
    {
        var duplicateName = await _dbContext.Groups.AnyAsync(g => g.Type == "Channel" && g.Name == request.Name.Trim() && !g.IsDeleted);
        if (duplicateName)
        {
            return null;
        }

        var strategy = _dbContext.Database.CreateExecutionStrategy();
        var channelId = await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync();

            var conversation = new Conversation
            {
                Type = "Channel",
                CreatedAt = DateTime.UtcNow
            };
            _dbContext.Conversations.Add(conversation);
            await _dbContext.SaveChangesAsync();

            var group = new Group
            {
                ConversationId = conversation.Id,
                Name = request.Name.Trim(),
                Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                AvatarUrl = request.AvatarUrl,
                OwnerId = currentUserId,
                Type = "Channel",
                IsPublic = request.IsPublic,
                CreatedAt = DateTime.UtcNow,
                Settings = new GroupSettings
                {
                    WhoCanSendMessage = "OnlyAdmins",
                    WhoCanAddMember = "OnlyAdmins",
                    WhoCanEditInfo = "OnlyAdmins"
                }
            };
            _dbContext.Groups.Add(group);
            await _dbContext.SaveChangesAsync();

            var channel = new Channel
            {
                Id = group.Id,
                Category = string.IsNullOrWhiteSpace(request.Category) ? null : request.Category.Trim(),
                SubscriberCount = 1,
                PostCount = 0
            };
            _dbContext.Channels.Add(channel);

            _dbContext.UserGroups.Add(new UserGroup
            {
                GroupId = group.Id,
                UserId = currentUserId,
                Role = "Owner",
                JoinedAt = DateTime.UtcNow
            });
            _dbContext.UserChannels.Add(new UserChannel
            {
                ChannelId = group.Id,
                UserId = currentUserId,
                SubscribedAt = DateTime.UtcNow,
                NotificationSetting = "All"
            });
            _dbContext.UserConversations.Add(new UserConversation
            {
                ConversationId = conversation.Id,
                UserId = currentUserId,
                JoinedAt = DateTime.UtcNow
            });

            await _dbContext.SaveChangesAsync();
            await transaction.CommitAsync();
            return group.Id;
        });

        _logger.LogInformation("Channel {ChannelId} created by user {UserId}", channelId, currentUserId);
        return await GetChannelAsync(channelId, currentUserId);
    }

    public async Task<ChannelDto?> GetChannelAsync(Guid channelId, Guid currentUserId)
    {
        var channel = await BuildChannelQuery().FirstOrDefaultAsync(c => c.Id == channelId && !c.Group.IsDeleted);
        return channel == null ? null : MapToDto(channel, currentUserId);
    }

    public async Task<List<ChannelDto>> ExploreChannelsAsync(Guid currentUserId, string? query, string? category, int skip = 0, int limit = 50)
    {
        var safeLimit = Math.Clamp(limit, 1, 100);
        var channels = BuildChannelQuery().Where(c => c.Group.IsPublic && !c.Group.IsDeleted);

        if (!string.IsNullOrWhiteSpace(query))
        {
            var safeQuery = query.Trim();
            channels = channels.Where(c => c.Group.Name.Contains(safeQuery) || (c.Group.Description != null && c.Group.Description.Contains(safeQuery)));
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            channels = channels.Where(c => c.Category == category);
        }

        // Personalized recommendation: gather categories the user is already
        // subscribed to so we can boost similar channels and exclude duplicates.
        var subscribedChannelIds = await _dbContext.UserChannels
            .Where(uc => uc.UserId == currentUserId)
            .Select(uc => uc.ChannelId)
            .ToListAsync();

        var preferredCategories = await _dbContext.Channels
            .Where(c => subscribedChannelIds.Contains(c.Id) && c.Category != null)
            .Select(c => c.Category!)
            .Distinct()
            .ToListAsync();

        // Exclude channels the user already follows from explore results
        if (subscribedChannelIds.Count > 0)
        {
            channels = channels.Where(c => !subscribedChannelIds.Contains(c.Id));
        }

        var fetched = await channels
            .OrderByDescending(c => c.SubscriberCount)
            .ThenBy(c => c.Group.Name)
            .Take(safeLimit * 2 + 50)
            .ToListAsync();

        // Re-rank in memory: boost channels matching the user's preferred categories.
        var ranked = fetched
            .Select(c => new
            {
                Channel = c,
                Score = (c.Category != null && preferredCategories.Contains(c.Category) ? 1_000_000 : 0)
                    + c.SubscriberCount,
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Channel.Group.Name)
            .Skip(Math.Max(0, skip))
            .Take(safeLimit)
            .Select(x => x.Channel)
            .ToList();

        return ranked.Select(c => MapToDto(c, currentUserId)).ToList();
    }

    public async Task<bool> SubscribeAsync(Guid channelId, Guid currentUserId)
    {
        var channel = await _dbContext.Channels.Include(c => c.Group).FirstOrDefaultAsync(c => c.Id == channelId && !c.Group.IsDeleted);
        if (channel == null) return false;

        var member = await _dbContext.UserGroups.FirstOrDefaultAsync(ug => ug.GroupId == channelId && ug.UserId == currentUserId);
        if (member?.IsBanned == true) return false;

        var alreadySubscribed = await _dbContext.UserChannels.AnyAsync(uc => uc.ChannelId == channelId && uc.UserId == currentUserId);
        if (alreadySubscribed) return true;

        _dbContext.UserChannels.Add(new UserChannel
        {
            ChannelId = channelId,
            UserId = currentUserId,
            NotificationSetting = "All",
            SubscribedAt = DateTime.UtcNow
        });
        // A member already has the conversation row, for example after an unban.
        if (!await _dbContext.UserConversations.AnyAsync(uc => uc.ConversationId == channel.Group.ConversationId && uc.UserId == currentUserId))
        {
            _dbContext.UserConversations.Add(new UserConversation
            {
                ConversationId = channel.Group.ConversationId,
                UserId = currentUserId,
                JoinedAt = DateTime.UtcNow
            });
        }
        // Unsubscribing turned the member's push off (D-58).
        if (member?.NotificationLevel == "None")
        {
            member.NotificationLevel = "All";
        }
        channel.SubscriberCount++;
        await _dbContext.SaveChangesAsync();
        return true;
    }

    public async Task<bool> UnsubscribeAsync(Guid channelId, Guid currentUserId)
    {
        var channel = await _dbContext.Channels.Include(c => c.Group).FirstOrDefaultAsync(c => c.Id == channelId);
        if (channel == null) return false;

        var member = await _dbContext.UserGroups.FirstOrDefaultAsync(ug => ug.GroupId == channelId && ug.UserId == currentUserId);
        if (member?.Role == "Owner") return false;

        var subscription = await _dbContext.UserChannels.FirstOrDefaultAsync(uc => uc.ChannelId == channelId && uc.UserId == currentUserId);
        if (subscription == null) return true;

        _dbContext.UserChannels.Remove(subscription);
        channel.SubscriberCount = Math.Max(0, channel.SubscriberCount - 1);
        // An active member keeps access, so only the push stops; they can turn it on again (D-58).
        if (member is { IsApproved: true, IsBanned: false })
        {
            member.NotificationLevel = "None";
            await _dbContext.SaveChangesAsync();
            return true;
        }

        var userConversation = await _dbContext.UserConversations.FirstOrDefaultAsync(uc => uc.ConversationId == channel.Group.ConversationId && uc.UserId == currentUserId);
        if (userConversation != null)
        {
            _dbContext.UserConversations.Remove(userConversation);
        }
        await _dbContext.SaveChangesAsync();
        await _evictor.EvictAsync(channel.Group.ConversationId, [currentUserId]);
        return true;
    }

    public async Task<MessageDto?> CreatePostAsync(Guid channelId, Guid currentUserId, ChannelPostRequest request)
    {
        var channel = await _dbContext.Channels
            .Include(c => c.Group)
            .FirstOrDefaultAsync(c => c.Id == channelId && !c.Group.IsDeleted);
        if (channel == null) return null;

        var canPost = await _dbContext.UserGroups.AnyAsync(ug => ug.GroupId == channelId && ug.UserId == currentUserId && !ug.IsBanned && ug.IsApproved && (ug.Role == "Owner" || ug.Role == "Admin"));
        if (!canPost) return null;

        var sendRequest = new SendMessageRequest
        {
            ConversationId = channel.Group.ConversationId,
            Content = request.Content,
            Type = request.Type,
            MediaUrl = request.MediaUrl,
            ThumbnailUrl = request.ThumbnailUrl,
            Metadata = request.Metadata
        };

        // Scheduled post: store with IsScheduled=true; the background scheduler
        // will publish + broadcast when due. Don't bump channel counters yet.
        if (request.ScheduledAt.HasValue && request.ScheduledAt.Value > DateTime.UtcNow.AddSeconds(5))
        {
            return await _messageService.CreateScheduledMessageAsync(currentUserId, sendRequest, request.ScheduledAt.Value);
        }

        var message = await _messageService.CreateMessageAsync(currentUserId, sendRequest);

        channel.PostCount++;
        channel.LastPostAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();
        return message;
    }

    public async Task<ReadReceiptResult?> TrackViewAsync(Guid channelId, string postId, Guid currentUserId)
    {
        var isSubscribed = await _dbContext.UserChannels.AnyAsync(uc => uc.ChannelId == channelId && uc.UserId == currentUserId);
        if (!isSubscribed) return null;

        var isAdminOrBanned = await _dbContext.UserGroups.AnyAsync(ug => ug.GroupId == channelId && ug.UserId == currentUserId && (ug.IsBanned || ug.Role == "Owner" || ug.Role == "Admin"));
        if (isAdminOrBanned) return null;

        var conversationId = await _dbContext.Groups
            .Where(g => g.Id == channelId)
            .Select(g => g.ConversationId)
            .FirstOrDefaultAsync();
        return await _messageService.TrackViewAsync(postId, conversationId, currentUserId);
    }

    private IQueryable<Channel> BuildChannelQuery()
    {
        return _dbContext.Channels
            .Include(c => c.Group)
            .ThenInclude(g => g.UserGroups)
            .Include(c => c.Group)
            .ThenInclude(g => g.Settings)
            .Include(c => c.UserChannels);
    }

    private static ChannelDto MapToDto(Channel channel, Guid currentUserId)
    {
        var currentRole = channel.Group.UserGroups.FirstOrDefault(ug => ug.UserId == currentUserId && !ug.IsBanned && ug.IsApproved)?.Role;
        return new ChannelDto
        {
            Id = channel.Id,
            ConversationId = channel.Group.ConversationId,
            Name = channel.Group.Name,
            Description = channel.Group.Description,
            AvatarUrl = channel.Group.AvatarUrl,
            OwnerId = channel.Group.OwnerId,
            IsPublic = channel.Group.IsPublic,
            Category = channel.Category,
            SubscriberCount = channel.SubscriberCount,
            PostCount = channel.PostCount,
            CreatedAt = channel.Group.CreatedAt,
            IsSubscribed = channel.UserChannels.Any(uc => uc.UserId == currentUserId),
            CurrentUserRole = currentRole
        };
    }
}
