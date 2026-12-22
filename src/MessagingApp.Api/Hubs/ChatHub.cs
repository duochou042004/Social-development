using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Collections.Concurrent;
using MessagingApp.Api.Data;
using MessagingApp.Api.Services;
using MessagingApp.Api.DTOs;

namespace MessagingApp.Api.Hubs;

// HubGuardFilter limits the calls and applies the validation attributes on the parameters (F-13).
[Authorize]
public class ChatHub : Hub
{
    private readonly IMessageService _messageService;
    private readonly IConversationService _conversationService;
    private readonly IUserService _userService;
    private readonly IGroupService _groupService;
    private readonly MessagingDbContext _dbContext;
    private readonly IConnectionRegistry _connectionRegistry;
    private readonly ILogger<ChatHub> _logger;

    public ChatHub(
        IMessageService messageService,
        IConversationService conversationService,
        IUserService userService,
        IGroupService groupService,
        MessagingDbContext dbContext,
        IConnectionRegistry connectionRegistry,
        ILogger<ChatHub> logger)
    {
        _messageService = messageService;
        _conversationService = conversationService;
        _userService = userService;
        _groupService = groupService;
        _dbContext = dbContext;
        _connectionRegistry = connectionRegistry;
        _logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        var userId = GetUserId();
        if (userId.HasValue)
        {
            await _connectionRegistry.AddConnectionAsync(userId.Value, Context.ConnectionId);
            await _userService.UpdateLastSeenAsync(userId.Value);
            _logger.LogInformation("User {UserId} connected with connectionId {ConnectionId}",
                userId.Value, Context.ConnectionId);

            var conversationIdsQuery = _dbContext.UserConversations
                .AsNoTracking()
                .Where(uc => uc.UserId == userId.Value)
                .Select(uc => uc.ConversationId);
            var conversationIds = await conversationIdsQuery.ToListAsync();

            foreach (var conversationId in conversationIds)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, GetSignalRGroupName(conversationId));
            }

            // Access lost while joining: the eviction ran before the join (F-05).
            foreach (var conversationId in conversationIds.Except(await conversationIdsQuery.ToListAsync()))
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, GetSignalRGroupName(conversationId));
            }

            // Re-deliver any messages this user has not yet been confirmed to
            // receive (DeliveredTo is the source of truth — works for groups too,
            // where the global Status field can no longer reliably distinguish
            // per-recipient delivery).
            var pendingMessages = await _messageService.GetPendingMessagesForUserAsync(userId.Value);

            if (pendingMessages.Count > 0)
            {
                _logger.LogInformation("Delivering {Count} pending messages to user {UserId}", 
                    pendingMessages.Count, userId.Value);

                foreach (var message in pendingMessages)
                {
                    // For 1-1 the global Status flip to "delivered" still drives
                    // the sender-side double-tick. For groups the value is shared
                    // and we accept it ratchets to "delivered" once any recipient
                    // is delivered — the per-user truth lives in DeliveredTo.
                    await _messageService.UpdateMessageStatusAsync(message.Id, "delivered");
                    await _messageService.MarkDeliveredAsync(message.Id, userId.Value);
                    message.Status = "delivered";

                    await Clients.Caller.SendAsync("ReceiveMessage", message);

                    // UnreadCount was already incremented at send-time for every
                    // non-sender participant, so we deliberately do NOT bump it
                    // again here. Doing so would over-count after each reconnect.

                    if (await _connectionRegistry.IsOnlineAsync(message.SenderId))
                    {
                        await Clients.User(message.SenderId.ToString()).SendAsync("MessageStatusUpdated", new
                        {
                            MessageId = message.Id,
                            Status = "delivered",
                            ReadAt = (DateTime?)null
                        });

                        _logger.LogInformation("Notified sender {SenderId} that message {MessageId} was delivered",
                            message.SenderId, message.Id);
                    }
                }
            }
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = GetUserId();
        if (userId.HasValue)
        {
            await _connectionRegistry.RemoveConnectionAsync(userId.Value, Context.ConnectionId);
            await _userService.UpdateLastSeenAsync(userId.Value);
            _logger.LogInformation("User {UserId} disconnected connectionId {ConnectionId}", userId.Value, Context.ConnectionId);
        }

        await base.OnDisconnectedAsync(exception);
    }

    public async Task NotifyLogout()
    {
        var userId = GetUserId();
        if (userId.HasValue)
        {
            var removed = await _connectionRegistry.RemoveConnectionAsync(userId.Value, Context.ConnectionId);
            await _userService.UpdateLastSeenAsync(userId.Value);
            _logger.LogInformation("NotifyLogout by user {UserId} on connectionId {ConnectionId}; removed: {Removed}",
                userId.Value, Context.ConnectionId, removed);
        }
    }

    // The result is the sender's acknowledgement (ADR-0003): Sent only once the message is stored,
    // Failed when that is not known; a retry with the same TempId is always safe. MessageError is
    // also sent for clients that ignore the result.
    public async Task<SendAck> SendMessage([Required] SendMessageRequest request)
    {
        var userId = GetUserId();
        if (!userId.HasValue)
        {
            _logger.LogWarning("SendMessage called by unauthorized user");
            return FailedAck(request.TempId, SendAckErrors.Unauthenticated);
        }

        ConversationDto? conversation;
        MessageDto message;
        try
        {
            conversation = await _conversationService.GetConversationByIdAsync(
                request.ConversationId, userId.Value);

            if (conversation == null)
            {
                _logger.LogWarning("Conversation not found: {ConversationId}", request.ConversationId);
                await Clients.Caller.SendAsync("MessageError", "Failed to send message");
                return FailedAck(request.TempId, SendAckErrors.NotFound);
            }

            // Create message only after authorization has been confirmed.
            message = await _messageService.CreateMessageAsync(userId.Value, request);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending message");
            await Clients.Caller.SendAsync("MessageError", "Failed to send message");
            return FailedAck(request.TempId, ex switch
            {
                UnauthorizedAccessException => SendAckErrors.Forbidden,
                // FormatException: a reply target that is not a message ID.
                ArgumentException or FormatException => SendAckErrors.InvalidRequest,
                _ => SendAckErrors.ServerError,
            });
        }

        var ack = new SendAck(request.TempId, message.Id, SendAck.Sent, message.CreatedAt, null);

        // The message is stored: a failure from here on must not make the sender send it again.
        try
        {
            if (message.IsRetry)
            {
                _logger.LogInformation("Retried send of message {MessageId}", message.Id);
                await Clients.Caller.SendAsync("MessageSent", message);
                return ack;
            }

            if (conversation.Type is "Group" or "Channel")
            {
                await Clients.Group(GetSignalRGroupName(request.ConversationId)).SendAsync(conversation.Type == "Channel" ? "ChannelPostPublished" : "GroupMessageSent", request.ConversationId, message);
            }

            // Confirm to sender FIRST with initial status='sent'
            await Clients.Caller.SendAsync("MessageSent", message);

            // Realtime fan-out + per-recipient bookkeeping. We MUST iterate every
            // non-sender participant (even offline ones) so that:
            //   - UnreadCount is bumped on the server side, ensuring conversation
            //     badges are correct when the offline user reconnects;
            //   - DeliveredTo[] is the source of truth for per-user delivery in
            //     groups (the global Status field cannot represent this).
            bool messageDelivered = false;
            foreach (var participant in conversation.Participants)
            {
                if (participant.Id == userId.Value)
                {
                    continue;
                }

                // Always bump unread for the recipient. If they're currently
                // viewing the conversation in another tab, their MarkConversationAsRead
                // / MessageRead handler will reset it.
                await _conversationService.IncrementUnreadCountAsync(request.ConversationId, participant.Id);

                if (await _connectionRegistry.IsOnlineAsync(participant.Id))
                {
                    try
                    {
                        message.Status = "delivered";
                        await Clients.User(participant.Id.ToString()).SendAsync("ReceiveMessage", message);

                        messageDelivered = true;

                        await _messageService.UpdateMessageStatusAsync(message.Id, "delivered");
                        await _messageService.MarkDeliveredAsync(message.Id, participant.Id);

                        await Clients.Caller.SendAsync("MessageStatusUpdated", new
                        {
                            MessageId = message.Id,
                            Status = "delivered",
                            ReadAt = (DateTime?)null
                        });

                        _logger.LogInformation("Message {MessageId} delivered to recipient {ParticipantId}",
                            message.Id, participant.Id);
                    }
                    catch (Exception sendEx)
                    {
                        // Only the connection's own disconnect removes it from presence (F-08).
                        _logger.LogWarning(sendEx, "Failed to deliver message {MessageId} to participant {ParticipantId}",
                            message.Id, participant.Id);
                    }
                }
            }
            
            if (!messageDelivered)
            {
                _logger.LogInformation("Message {MessageId} NOT delivered - recipient offline", message.Id);
            }

            // Realtime mention fan-out: notify each mentioned user with a dedicated event
            // so the client can surface a toast / browser notification distinct from a
            // normal message receive.
            if (message.Mentions != null && message.Mentions.Count > 0)
            {
                var senderName = conversation.Participants
                    .FirstOrDefault(p => p.Id == userId.Value)?.DisplayName
                    ?? message.SenderDisplayName
                    ?? "Someone";

                foreach (var mentionedId in message.Mentions.Distinct())
                {
                    // Only conversation participants may receive a mention preview (F-04).
                    if (mentionedId == userId.Value || conversation.Participants.All(p => p.Id != mentionedId))
                    {
                        continue;
                    }

                    if (await _connectionRegistry.IsOnlineAsync(mentionedId))
                    {
                        try
                        {
                            await Clients.User(mentionedId.ToString()).SendAsync("MentionReceived", new
                            {
                                MessageId = message.Id,
                                ConversationId = request.ConversationId,
                                ConversationType = conversation.Type,
                                FromUserId = userId.Value,
                                FromDisplayName = senderName,
                                Preview = string.IsNullOrEmpty(message.Content)
                                    ? "[media]"
                                    : (message.Content.Length > 140 ? message.Content[..140] + "…" : message.Content),
                                SentAt = message.CreatedAt
                            });
                        }
                        catch (Exception mentionEx)
                        {
                            _logger.LogWarning(mentionEx, "Failed to send MentionReceived to user {UserId}", mentionedId);
                        }
                    }
                }
            }

            _logger.LogInformation("Message sent: {MessageId} in conversation {ConversationId}", 
                message.Id, request.ConversationId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Message {MessageId} is stored, but telling its recipients failed", message.Id);
        }

        return ack;
    }

    internal static SendAck FailedAck(string? clientMessageId, string error)
        => new(clientMessageId, null, SendAck.Failed, null, error);

    public async Task JoinGroup(Guid groupId)
    {
        var userId = GetUserId();
        if (!userId.HasValue) return;

        var group = await _groupService.GetGroupAsync(groupId, userId.Value);
        if (group == null)
        {
            await Clients.Caller.SendAsync("MessageError", "Cannot join group hub");
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GetSignalRGroupName(group.ConversationId));

        // Access lost while joining: the eviction ran before the join (F-05). Same rule as
        // GetGroupAsync, but not answered from entities this context already tracks.
        var stillMember = false;
        try
        {
            stillMember = await _dbContext.UserGroups.AnyAsync(ug =>
                ug.GroupId == groupId && ug.UserId == userId.Value && !ug.IsBanned && ug.IsApproved && !ug.Group.IsDeleted);
        }
        finally
        {
            // Also when the check itself fails.
            if (!stillMember)
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, GetSignalRGroupName(group.ConversationId));
            }
        }

        if (!stillMember)
        {
            await Clients.Caller.SendAsync("MessageError", "Cannot join group hub");
            return;
        }

        await Clients.Caller.SendAsync("JoinedGroup", groupId);
    }

    public async Task LeaveGroup(Guid groupId)
    {
        var userId = GetUserId();
        if (!userId.HasValue) return;

        var group = await _groupService.GetGroupAsync(groupId, userId.Value);
        if (group == null) return;

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, GetSignalRGroupName(group.ConversationId));
        await Clients.Caller.SendAsync("LeftGroup", groupId);
    }

    // Phase 2: Send media message
    public async Task<SendAck> SendMediaMessage(Guid conversationId, [Required] string mediaUrl, [Required] string type, string? thumbnailUrl, MessageMetadataDto? metadata, string? replyToMessageId, [StringLength(SendMessageRequest.MaxClientIdLength)] string? tempId)
    {
        return await SendMessage(new SendMessageRequest
        {
            ConversationId = conversationId,
            Type = type,
            MediaUrl = mediaUrl,
            ThumbnailUrl = thumbnailUrl,
            Metadata = metadata,
            ReplyToMessageId = replyToMessageId,
            TempId = tempId
        });
    }

    // Phase 2: Edit message
    public async Task EditMessage([Required] string messageId, [Required, StringLength(SendMessageRequest.MaxContentLength)] string newContent)
    {
        var userId = GetUserId();
        if (!userId.HasValue) return;

        try
        {
            var message = await _messageService.EditMessageAsync(messageId, userId.Value, newContent);
            
            if (message == null)
            {
                await Clients.Caller.SendAsync("MessageError", "Cannot edit message");
                return;
            }

            var conversation = await _conversationService.GetConversationByIdAsync(message.ConversationId, userId.Value);
            if (conversation == null) return;

            // Notify all participants about the edit
            foreach (var participant in conversation.Participants)
            {
                if (await _connectionRegistry.IsOnlineAsync(participant.Id))
                {
                    await Clients.User(participant.Id.ToString()).SendAsync("MessageEdited", message);
                }
            }

            _logger.LogInformation("Message {MessageId} edited by user {UserId}", messageId, userId.Value);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error editing message");
            await Clients.Caller.SendAsync("MessageError", "Failed to edit message");
        }
    }

    // Phase 2: Delete message
    public async Task DeleteMessage([Required] string messageId, bool deleteForEveryone)
    {
        var userId = GetUserId();
        if (!userId.HasValue) return;

        try
        {
            var message = await _messageService.GetMessageByIdAsync(messageId);
            if (message == null) return;

            var result = await _messageService.DeleteMessageAsync(messageId, userId.Value, deleteForEveryone);
            
            if (!result)
            {
                await Clients.Caller.SendAsync("MessageError", "Cannot delete message");
                return;
            }

            if (deleteForEveryone)
            {
                var conversation = await _conversationService.GetConversationByIdAsync(message.ConversationId, userId.Value);
                if (conversation == null) return;

                // Notify all participants about the deletion
                foreach (var participant in conversation.Participants)
                {
                    if (await _connectionRegistry.IsOnlineAsync(participant.Id))
                    {
                        await Clients.User(participant.Id.ToString()).SendAsync("MessageDeleted", new
                        {
                            MessageId = messageId,
                            ConversationId = message.ConversationId,
                            DeletedForEveryone = true
                        });
                    }
                }
            }
            else
            {
                // Only notify the user who deleted
                await Clients.Caller.SendAsync("MessageDeleted", new
                {
                    MessageId = messageId,
                    ConversationId = message.ConversationId,
                    DeletedForEveryone = false
                });
            }

            _logger.LogInformation("Message {MessageId} deleted by user {UserId}, forEveryone: {ForEveryone}", 
                messageId, userId.Value, deleteForEveryone);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting message");
            await Clients.Caller.SendAsync("MessageError", "Failed to delete message");
        }
    }

    // Phase 2: Add reaction
    public async Task AddReaction([Required] string messageId, [Required, StringLength(32)] string emoji)
    {
        var userId = GetUserId();
        if (!userId.HasValue) return;

        try
        {
            var message = await _messageService.AddReactionAsync(messageId, userId.Value, emoji);
            
            if (message == null)
            {
                await Clients.Caller.SendAsync("MessageError", "Cannot add reaction");
                return;
            }

            var conversation = await _conversationService.GetConversationByIdAsync(message.ConversationId, userId.Value);
            if (conversation == null) return;

            // Notify all participants about the reaction
            foreach (var participant in conversation.Participants)
            {
                if (await _connectionRegistry.IsOnlineAsync(participant.Id))
                {
                    await Clients.User(participant.Id.ToString()).SendAsync("ReactionUpdated", new
                    {
                        MessageId = messageId,
                        ConversationId = message.ConversationId,
                        Reactions = message.Reactions
                    });
                }
            }

            _logger.LogInformation("Reaction {Emoji} added to message {MessageId} by user {UserId}", 
                emoji, messageId, userId.Value);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding reaction");
            await Clients.Caller.SendAsync("MessageError", "Failed to add reaction");
        }
    }

    // Phase 2: Remove reaction
    public async Task RemoveReaction([Required] string messageId, [Required] string emoji)
    {
        var userId = GetUserId();
        if (!userId.HasValue) return;

        try
        {
            var message = await _messageService.RemoveReactionAsync(messageId, userId.Value, emoji);
            
            if (message == null)
            {
                await Clients.Caller.SendAsync("MessageError", "Cannot remove reaction");
                return;
            }

            var conversation = await _conversationService.GetConversationByIdAsync(message.ConversationId, userId.Value);
            if (conversation == null) return;

            // Notify all participants about the reaction removal
            foreach (var participant in conversation.Participants)
            {
                if (await _connectionRegistry.IsOnlineAsync(participant.Id))
                {
                    await Clients.User(participant.Id.ToString()).SendAsync("ReactionUpdated", new
                    {
                        MessageId = messageId,
                        ConversationId = message.ConversationId,
                        Reactions = message.Reactions
                    });
                }
            }

            _logger.LogInformation("Reaction {Emoji} removed from message {MessageId} by user {UserId}", 
                emoji, messageId, userId.Value);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing reaction");
            await Clients.Caller.SendAsync("MessageError", "Failed to remove reaction");
        }
    }

    // Phase 2: Forward message
    public async Task ForwardMessage([Required] string messageId, [Required] string toConversationId)
    {
        var userId = GetUserId();
        if (!userId.HasValue) return;

        try
        {
            var originalMessage = await _messageService.GetMessageByIdAsync(messageId);
            if (originalMessage == null)
            {
                await Clients.Caller.SendAsync("MessageError", "Message not found");
                return;
            }

            if (!await _messageService.CanAccessConversationAsync(userId.Value, originalMessage.ConversationId))
            {
                await Clients.Caller.SendAsync("MessageError", "Cannot forward this message");
                return;
            }

            if (!Guid.TryParse(toConversationId, out var targetConversationId))
            {
                await Clients.Caller.SendAsync("MessageError", "Invalid conversation ID");
                return;
            }

            var targetConversation = await _conversationService.GetConversationByIdAsync(targetConversationId, userId.Value);
            if (targetConversation == null)
            {
                await Clients.Caller.SendAsync("MessageError", "Conversation not found");
                return;
            }

            var request = new SendMessageRequest
            {
                ConversationId = targetConversationId,
                Content = originalMessage.Content,
                Type = originalMessage.Type,
                MediaUrl = originalMessage.MediaUrl,
                ThumbnailUrl = originalMessage.ThumbnailUrl,
                IsForwarded = true,
                Metadata = originalMessage.Metadata != null ? new MessageMetadataDto
                {
                    Duration = originalMessage.Metadata.Duration,
                    Size = originalMessage.Metadata.Size,
                    Width = originalMessage.Metadata.Width,
                    Height = originalMessage.Metadata.Height,
                    Waveform = originalMessage.Metadata.Waveform,
                    FileName = originalMessage.Metadata.FileName,
                    MimeType = originalMessage.Metadata.MimeType
                } : null
            };

            await SendMessage(request);

            _logger.LogInformation("Message {MessageId} forwarded to conversation {ToConversationId} by user {UserId}",
                messageId, toConversationId, userId.Value);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error forwarding message");
            await Clients.Caller.SendAsync("MessageError", "Failed to forward message");
        }
    }

    // Phase 2: Forward message to multiple conversations with optional comment
    public async Task ForwardMessages([Required] string messageId, [Required, MaxLength(50)] List<string> toConversationIds, [StringLength(SendMessageRequest.MaxContentLength)] string? comment)
    {
        var userId = GetUserId();
        if (!userId.HasValue) return;

        try
        {
            if (toConversationIds.Count == 0)
            {
                await Clients.Caller.SendAsync("MessageError", "Select at least one conversation");
                return;
            }

            var originalMessage = await _messageService.GetMessageByIdAsync(messageId);
            if (originalMessage == null)
            {
                await Clients.Caller.SendAsync("MessageError", "Message not found");
                return;
            }

            if (!await _messageService.CanAccessConversationAsync(userId.Value, originalMessage.ConversationId))
            {
                await Clients.Caller.SendAsync("MessageError", "Cannot forward this message");
                return;
            }

            foreach (var toConversationId in toConversationIds.Distinct())
            {
                if (!Guid.TryParse(toConversationId, out var targetConversationId))
                {
                    continue;
                }

                var targetConversation = await _conversationService.GetConversationByIdAsync(targetConversationId, userId.Value);
                if (targetConversation == null)
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(comment))
                {
                    var commentMessage = await _messageService.CreateMessageAsync(userId.Value, new SendMessageRequest
                    {
                        ConversationId = targetConversationId,
                        Content = comment.Trim(),
                        Type = "text"
                    });
                    await DeliverCreatedMessageAsync(userId.Value, commentMessage, targetConversation);
                }

                var request = new SendMessageRequest
                {
                    ConversationId = targetConversationId,
                    Content = originalMessage.Content,
                    Type = originalMessage.Type,
                    MediaUrl = originalMessage.MediaUrl,
                    ThumbnailUrl = originalMessage.ThumbnailUrl,
                    IsForwarded = true,
                    Metadata = originalMessage.Metadata != null ? new MessageMetadataDto
                    {
                        Duration = originalMessage.Metadata.Duration,
                        Size = originalMessage.Metadata.Size,
                        Width = originalMessage.Metadata.Width,
                        Height = originalMessage.Metadata.Height,
                        Waveform = originalMessage.Metadata.Waveform,
                        FileName = originalMessage.Metadata.FileName,
                        MimeType = originalMessage.Metadata.MimeType
                    } : null
                };

                var forwardedMessage = await _messageService.CreateMessageAsync(userId.Value, request);
                await DeliverCreatedMessageAsync(userId.Value, forwardedMessage, targetConversation);
            }

            _logger.LogInformation("Message {MessageId} forwarded to {Count} conversations by user {UserId}",
                messageId, toConversationIds.Count, userId.Value);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error forwarding messages");
            await Clients.Caller.SendAsync("MessageError", "Failed to forward message");
        }
    }

    private async Task DeliverCreatedMessageAsync(Guid senderId, MessageDto message, ConversationDto conversation)
    {
        await Clients.Caller.SendAsync("MessageSent", message);

        var delivered = false;
        foreach (var participant in conversation.Participants)
        {
            if (participant.Id == senderId) continue;

            if (await _connectionRegistry.IsOnlineAsync(participant.Id))
            {
                message.Status = "delivered";
                await Clients.User(participant.Id.ToString()).SendAsync("ReceiveMessage", message);
                await _conversationService.IncrementUnreadCountAsync(message.ConversationId, participant.Id);
                delivered = true;
            }
        }

        if (delivered)
        {
            await _messageService.UpdateMessageStatusAsync(message.Id, "delivered");
            await Clients.Caller.SendAsync("MessageStatusUpdated", new
            {
                MessageId = message.Id,
                Status = "delivered",
                ReadAt = (DateTime?)null
            });
        }
    }

    public async Task TypingIndicator(Guid conversationId, bool isTyping)
    {
        var userId = GetUserId();
        if (!userId.HasValue)
        {
            return;
        }

        try
        {
            var conversation = await _conversationService.GetConversationByIdAsync(conversationId, userId.Value);
            if (conversation == null)
            {
                return;
            }

            foreach (var participant in conversation.Participants)
            {
                if (participant.Id != userId.Value && await _connectionRegistry.IsOnlineAsync(participant.Id))
                {
                    await Clients.User(participant.Id.ToString()).SendAsync("UserTyping", new
                    {
                        ConversationId = conversationId,
                        UserId = userId.Value,
                        IsTyping = isTyping
                    });
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending typing indicator");
        }
    }

    public async Task MarkConversationAsRead(Guid conversationId)
    {
        var userId = GetUserId();
        if (!userId.HasValue)
        {
            return;
        }

        try
        {
            var conversation = await _conversationService.GetConversationByIdAsync(conversationId, userId.Value);
            if (conversation == null)
            {
                return;
            }

            var unreadMessages = await _messageService.GetUnreadMessagesAsync(conversationId, userId.Value);
            
            if (unreadMessages.Count == 0)
            {
                // Messages can be read or deleted without the counter being reset.
                await _conversationService.ResetUnreadCountAsync(conversationId, userId.Value);
                _logger.LogInformation("No unread messages in conversation {ConversationId} for user {UserId}",
                    conversationId, userId.Value);
                return;
            }

            _logger.LogInformation("Marking {Count} messages as read in conversation {ConversationId}",
                unreadMessages.Count, conversationId);

            foreach (var message in unreadMessages)
            {
                if (message.Status == "sent")
                {
                    await _messageService.UpdateMessageStatusAsync(message.Id, "delivered");
                    
                    foreach (var participant in conversation.Participants)
                    {
                        if (participant.Id != userId.Value && await _connectionRegistry.IsOnlineAsync(participant.Id))
                        {
                            await Clients.User(participant.Id.ToString()).SendAsync("MessageStatusUpdated", new
                            {
                                MessageId = message.Id,
                                Status = "delivered"
                            });
                        }
                    }
                }
            }

            var receipt = await _messageService.MarkMessagesReadAsync(
                unreadMessages.Select(m => m.Id).ToList(), conversationId, userId.Value);

            await _conversationService.ResetUnreadCountAsync(conversationId, userId.Value);

            // Read receipts off, or another device of this user was first (F-06).
            if (receipt is not { ShouldBroadcast: true })
            {
                return;
            }

            // Resolve viewer display name once for the broadcast.
            var viewerName = conversation.Participants.FirstOrDefault(p => p.Id == userId.Value)?.DisplayName
                             ?? string.Empty;
            var viewedAt = DateTime.UtcNow;

            // Realtime viewer fan-out: tell EVERYONE in the conversation (including the
            // sender and the reader) so eye-icon counters and viewer lists update without
            // a full reload. Sent to the SignalR group so all open tabs receive it.
            await Clients.Group(GetSignalRGroupName(conversationId)).SendAsync("MessageViewersUpdated", new
            {
                ConversationId = conversationId,
                ViewerId = userId.Value,
                ViewerDisplayName = viewerName,
                ViewedAt = viewedAt,
                MessageIds = unreadMessages.Select(m => m.Id).ToList()
            });

            foreach (var participant in conversation.Participants)
            {
                if (participant.Id != userId.Value && await _connectionRegistry.IsOnlineAsync(participant.Id))
                {
                    await Clients.User(participant.Id.ToString()).SendAsync("ConversationMarkedAsRead", new
                    {
                        ConversationId = conversationId,
                        MessageIds = unreadMessages.Select(m => m.Id).ToList(),
                        Status = "read",
                        ReadAt = viewedAt
                    });
                    
                    _logger.LogInformation("Sent ConversationMarkedAsRead to participant {ParticipantId}, messageIds: {MessageIds}",
                        participant.Id, string.Join(", ", unreadMessages.Select(m => m.Id)));
                }
            }

            _logger.LogInformation("Conversation {ConversationId} marked as read by user {UserId}",
                conversationId, userId.Value);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error marking conversation as read");
        }
    }

    public async Task MessageRead([Required] string messageId, Guid conversationId)
    {
        var userId = GetUserId();
        if (!userId.HasValue)
        {
            return;
        }

        try
        {
            _logger.LogInformation("Marking message {MessageId} as read by user {UserId}", 
                messageId, userId.Value);

            var receipt = await _messageService.MarkMessageReadAsync(messageId, conversationId, userId.Value);
            if (receipt == null)
            {
                return;
            }

            await _conversationService.ResetUnreadCountAsync(receipt.ConversationId, userId.Value);

            // Read receipts off, or already read, for example on another device (F-06).
            if (!receipt.ShouldBroadcast)
            {
                return;
            }

            var conversation = await _conversationService.GetConversationByIdAsync(conversationId, userId.Value);
            if (conversation == null)
            {
                return;
            }

            var readAt = DateTime.UtcNow;

            // Realtime viewer broadcast: every participant (including sender) needs to
            // see the eye-icon counter update without reloading.
            var viewerName = conversation.Participants.FirstOrDefault(p => p.Id == userId.Value)?.DisplayName
                             ?? string.Empty;
            await Clients.Group(GetSignalRGroupName(conversationId)).SendAsync("MessageViewersUpdated", new
            {
                ConversationId = conversationId,
                ViewerId = userId.Value,
                ViewerDisplayName = viewerName,
                ViewedAt = readAt,
                MessageIds = new[] { messageId }
            });

            foreach (var participant in conversation.Participants)
            {
                if (participant.Id != userId.Value && await _connectionRegistry.IsOnlineAsync(participant.Id))
                {
                    await Clients.User(participant.Id.ToString()).SendAsync("MessageStatusUpdated", new
                    {
                        MessageId = messageId,
                        Status = "read",
                        ReadAt = readAt
                    });
                    
                    _logger.LogInformation("Sent read status for message {MessageId} to participant {ParticipantId}",
                        messageId, participant.Id);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating message read status");
        }
    }

    private Guid? GetUserId()
    {
        var userIdClaim = Context.User?.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim != null && Guid.TryParse(userIdClaim.Value, out var userId))
        {
            return userId;
        }

        return null;
    }

    internal static string GetSignalRGroupName(Guid conversationId) => $"conversation:{conversationId}";
}