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
    private readonly MessageDeliveryService _delivery;
    private readonly ILogger<ChatHub> _logger;

    public ChatHub(
        IMessageService messageService,
        IConversationService conversationService,
        IUserService userService,
        IGroupService groupService,
        MessagingDbContext dbContext,
        IConnectionRegistry connectionRegistry,
        MessageDeliveryService delivery,
        ILogger<ChatHub> logger)
    {
        _messageService = messageService;
        _conversationService = conversationService;
        _userService = userService;
        _groupService = groupService;
        _dbContext = dbContext;
        _connectionRegistry = connectionRegistry;
        _delivery = delivery;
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

            var conversationIdsQuery = _dbContext.ActiveUserConversations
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

        if (message.IsRetry)
        {
            _logger.LogInformation("Retried send of message {MessageId}", message.Id);
            try
            {
                await Clients.Caller.SendAsync("MessageSent", message);
            }
            catch (Exception ex)
            {
                // Stored by an earlier attempt: this must not make the sender send it again.
                _logger.LogError(ex, "Message {MessageId} is stored, but telling its sender failed", message.Id);
            }

            return ack;
        }

        await _delivery.DeliverAsync(Clients, Clients.Caller, message, conversation);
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

    // Phase 2: Edit message. This and the next commands return null, or why they were refused.
    public async Task<string?> EditMessage([Required] string messageId, [Required, StringLength(SendMessageRequest.MaxContentLength)] string newContent)
    {
        var userId = GetUserId();
        if (!userId.HasValue) return SendAckErrors.Unauthenticated;

        try
        {
            var message = await _messageService.EditMessageAsync(messageId, userId.Value, newContent);
            
            if (message == null)
            {
                return await RefuseAsync("Cannot edit message");
            }

            var conversation = await _conversationService.GetConversationByIdAsync(message.ConversationId, userId.Value);
            if (conversation == null) return null;

            // Notify all participants about the edit
            foreach (var participant in conversation.Participants)
            {
                if (await _connectionRegistry.IsOnlineAsync(participant.Id))
                {
                    await Clients.User(participant.Id.ToString()).SendAsync("MessageEdited", message);
                }
            }

            _logger.LogInformation("Message {MessageId} edited by user {UserId}", messageId, userId.Value);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error editing message");
            return await RefuseAsync("Failed to edit message");
        }
    }

    // Phase 2: Delete message
    public async Task<string?> DeleteMessage([Required] string messageId, bool deleteForEveryone)
    {
        var userId = GetUserId();
        if (!userId.HasValue) return SendAckErrors.Unauthenticated;

        try
        {
            var message = await _messageService.GetMessageByIdAsync(messageId);
            if (message == null) return await RefuseAsync("Message not found");

            var result = await _messageService.DeleteMessageAsync(messageId, userId.Value, deleteForEveryone);
            
            if (!result)
            {
                return await RefuseAsync("Cannot delete message");
            }

            if (deleteForEveryone)
            {
                var conversation = await _conversationService.GetConversationByIdAsync(message.ConversationId, userId.Value);
                if (conversation == null) return null;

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
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting message");
            return await RefuseAsync("Failed to delete message");
        }
    }

    // Phase 2: Add reaction
    public async Task<string?> AddReaction([Required] string messageId, [Required, StringLength(32)] string emoji)
    {
        var userId = GetUserId();
        if (!userId.HasValue) return SendAckErrors.Unauthenticated;

        try
        {
            var message = await _messageService.AddReactionAsync(messageId, userId.Value, emoji);
            
            if (message == null)
            {
                return await RefuseAsync("Cannot add reaction");
            }

            // At the limit the service changes nothing.
            var own = message.Reactions.Where(r => r.UserId == userId.Value).ToList();
            if (own.Count >= MessageService.MaxReactionsPerUser && own.All(r => r.Emoji != emoji))
            {
                return await RefuseAsync($"You can add at most {MessageService.MaxReactionsPerUser} reactions to a message");
            }

            var conversation = await _conversationService.GetConversationByIdAsync(message.ConversationId, userId.Value);
            if (conversation == null) return null;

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
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding reaction");
            return await RefuseAsync("Failed to add reaction");
        }
    }

    // Phase 2: Remove reaction
    public async Task<string?> RemoveReaction([Required] string messageId, [Required] string emoji)
    {
        var userId = GetUserId();
        if (!userId.HasValue) return SendAckErrors.Unauthenticated;

        try
        {
            var message = await _messageService.RemoveReactionAsync(messageId, userId.Value, emoji);
            
            if (message == null)
            {
                return await RefuseAsync("Cannot remove reaction");
            }

            var conversation = await _conversationService.GetConversationByIdAsync(message.ConversationId, userId.Value);
            if (conversation == null) return null;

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
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing reaction");
            return await RefuseAsync("Failed to remove reaction");
        }
    }

    // Phase 2: Forward message. Returns null, or why it was refused.
    public async Task<string?> ForwardMessage([Required] string messageId, [Required] string toConversationId)
    {
        var userId = GetUserId();
        if (!userId.HasValue) return SendAckErrors.Unauthenticated;

        if (!Guid.TryParse(toConversationId, out var targetConversationId))
        {
            return await RefuseAsync("Invalid conversation ID");
        }

        try
        {
            var outcome = await _delivery.ForwardAsync(Clients, Clients.Caller, userId.Value, messageId, [targetConversationId], null);
            return outcome.Error != null ? await RefuseAsync(outcome.Error)
                : outcome.Refused.Count > 0 ? await RefuseAsync(outcome.Failed ? "Failed to forward message" : "Cannot forward to this conversation")
                : null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error forwarding message");
            return await RefuseAsync("Failed to forward message");
        }
    }

    // Phase 2: Forward message to multiple conversations with optional comment
    public async Task<ForwardResult> ForwardMessages([Required] string messageId, [Required, MaxLength(50)] List<string> toConversationIds, [StringLength(SendMessageRequest.MaxContentLength)] string? comment)
    {
        var userId = GetUserId();
        if (!userId.HasValue) return new ForwardResult(SendAckErrors.Unauthenticated, toConversationIds);

        if (toConversationIds.Count == 0)
        {
            return new ForwardResult(await RefuseAsync("Select at least one conversation"), []);
        }

        try
        {
            var requested = toConversationIds.Distinct().ToList();
            var targets = requested.Where(id => Guid.TryParse(id, out _)).Select(Guid.Parse).ToList();
            var outcome = await _delivery.ForwardAsync(Clients, Clients.Caller, userId.Value, messageId, targets, comment);
            if (outcome.Error != null)
            {
                return new ForwardResult(await RefuseAsync(outcome.Error), requested);
            }

            var refused = requested.Where(id => !Guid.TryParse(id, out var target) || outcome.Refused.Contains(target)).ToList();
            return new ForwardResult(
                refused.Count == 0 ? null : await RefuseAsync($"Message not forwarded to {refused.Count} of {requested.Count} conversations"),
                refused);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error forwarding messages");
            return new ForwardResult(await RefuseAsync("Failed to forward message"), toConversationIds);
        }
    }

    // The result names the refused command; MessageError is also sent for clients that ignore results.
    private async Task<string> RefuseAsync(string error)
    {
        await Clients.Caller.SendAsync("MessageError", error);
        return error;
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