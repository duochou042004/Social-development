using MessagingApp.Api.DTOs;
using MessagingApp.Api.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace MessagingApp.Api.Services;

// Error: nothing was forwarded, and why. Refused: the targets that did not get the message. Failed: for
// at least one of them the cause was a server error, not a missing permission.
public sealed record ForwardOutcome(string? Error, List<MessageDto> Messages, List<Guid> Refused, bool Failed = false);

// The one path that tells participants about a stored message, and the one forward command, for the
// hub and for REST (F-14). The caller passes its SignalR clients and who gets the sender's events:
// the calling connection in the hub, all connections of the user in REST.
public sealed class MessageDeliveryService
{
    public const string MessageNotFound = "Message not found";

    private readonly IMessageService _messageService;
    private readonly IConversationService _conversationService;
    private readonly IConnectionRegistry _connectionRegistry;
    private readonly ILogger<MessageDeliveryService> _logger;

    public MessageDeliveryService(
        IMessageService messageService,
        IConversationService conversationService,
        IConnectionRegistry connectionRegistry,
        ILogger<MessageDeliveryService> logger)
    {
        _messageService = messageService;
        _conversationService = conversationService;
        _connectionRegistry = connectionRegistry;
        _logger = logger;
    }

    // A target that refuses the message, or fails, does not stop the others.
    public async Task<ForwardOutcome> ForwardAsync(
        IHubClients<IClientProxy> clients, IClientProxy sender, Guid userId, string messageId, IEnumerable<Guid> targets, string? comment)
    {
        var original = await _messageService.GetMessageByIdAsync(messageId);
        if (original == null)
        {
            return new ForwardOutcome(MessageNotFound, [], []);
        }

        if (original.IsDeletedForEveryone || original.IsSystemMessage
            || !await _messageService.CanAccessConversationAsync(userId, original.ConversationId))
        {
            return new ForwardOutcome("Cannot forward this message", [], []);
        }

        var outcome = new ForwardOutcome(null, [], []);
        foreach (var target in targets.Distinct())
        {
            try
            {
                var conversation = await _conversationService.GetConversationByIdAsync(target, userId);
                if (conversation == null)
                {
                    outcome.Refused.Add(target);
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(comment))
                {
                    await PostAsync(conversation, new SendMessageRequest { ConversationId = target, Content = comment.Trim() });
                }

                await PostAsync(conversation, new SendMessageRequest
                {
                    ConversationId = target,
                    Content = original.Content,
                    Type = original.Type,
                    MediaUrl = original.MediaUrl,
                    ThumbnailUrl = original.ThumbnailUrl,
                    IsForwarded = true,
                    // Without the album fields: the copy stands alone.
                    Metadata = original.Metadata == null ? null : new MessageMetadataDto
                    {
                        Duration = original.Metadata.Duration,
                        Size = original.Metadata.Size,
                        Width = original.Metadata.Width,
                        Height = original.Metadata.Height,
                        Waveform = original.Metadata.Waveform,
                        FileName = original.Metadata.FileName,
                        MimeType = original.Metadata.MimeType
                    }
                });
            }
            catch (UnauthorizedAccessException)
            {
                outcome.Refused.Add(target);
            }
            catch (Exception ex)
            {
                // The other targets may have the message already, so only this one is reported.
                _logger.LogError(ex, "Forwarding message {MessageId} to conversation {ConversationId} failed", messageId, target);
                outcome.Refused.Add(target);
                outcome = outcome with { Failed = true };
            }

            async Task PostAsync(ConversationDto conversation, SendMessageRequest request)
            {
                var message = await _messageService.CreateMessageAsync(userId, request);
                outcome.Messages.Add(message);
                await DeliverAsync(clients, sender, message, conversation);
            }
        }

        _logger.LogInformation("Message {MessageId} forwarded by user {UserId}; {Refused} targets refused",
            messageId, userId, outcome.Refused.Count);
        return outcome;
    }

    // Never throws: the message is stored, so a failure here must not make the sender send it again.
    public async Task DeliverAsync(IHubClients<IClientProxy> clients, IClientProxy sender, MessageDto message, ConversationDto conversation)
    {
        try
        {
            if (conversation.Type is "Group" or "Channel")
            {
                await clients.Group(ChatHub.GetSignalRGroupName(message.ConversationId)).SendAsync(conversation.Type == "Channel" ? "ChannelPostPublished" : "GroupMessageSent", message.ConversationId, message);
            }

            // Confirm to sender FIRST with initial status='sent'
            await sender.SendAsync("MessageSent", message);

            // Realtime fan-out + per-recipient bookkeeping. We MUST iterate every
            // non-sender participant (even offline ones) so that:
            //   - UnreadCount is bumped on the server side, ensuring conversation
            //     badges are correct when the offline user reconnects;
            //   - DeliveredTo[] is the source of truth for per-user delivery in
            //     groups (the global Status field cannot represent this).
            bool messageDelivered = false;
            foreach (var participant in conversation.Participants)
            {
                if (participant.Id == message.SenderId)
                {
                    continue;
                }

                // Always bump unread for the recipient. If they're currently
                // viewing the conversation in another tab, their MarkConversationAsRead
                // / MessageRead handler will reset it.
                await _conversationService.IncrementUnreadCountAsync(message.ConversationId, participant.Id);

                if (await _connectionRegistry.IsOnlineAsync(participant.Id))
                {
                    try
                    {
                        message.Status = "delivered";
                        await clients.User(participant.Id.ToString()).SendAsync("ReceiveMessage", message);

                        messageDelivered = true;

                        await _messageService.UpdateMessageStatusAsync(message.Id, "delivered");
                        await _messageService.MarkDeliveredAsync(message.Id, participant.Id);

                        await sender.SendAsync("MessageStatusUpdated", new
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
                    .FirstOrDefault(p => p.Id == message.SenderId)?.DisplayName
                    ?? message.SenderDisplayName
                    ?? "Someone";

                foreach (var mentionedId in message.Mentions.Distinct())
                {
                    // Only conversation participants may receive a mention preview (F-04).
                    if (mentionedId == message.SenderId || conversation.Participants.All(p => p.Id != mentionedId))
                    {
                        continue;
                    }

                    if (await _connectionRegistry.IsOnlineAsync(mentionedId))
                    {
                        try
                        {
                            await clients.User(mentionedId.ToString()).SendAsync("MentionReceived", new
                            {
                                MessageId = message.Id,
                                ConversationId = message.ConversationId,
                                ConversationType = conversation.Type,
                                FromUserId = message.SenderId,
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
                message.Id, message.ConversationId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Message {MessageId} is stored, but telling its recipients failed", message.Id);
        }
    }
}
