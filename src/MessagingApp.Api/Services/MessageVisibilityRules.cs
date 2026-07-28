using MessagingApp.Api.Models;

namespace MessagingApp.Api.Services;

// Central rules for references and user-visible reads. Scheduled channel posts
// remain private until the scheduler atomically publishes them.
public static class MessageVisibilityRules
{
    public static bool IsPublished(Message? message)
        => message is { IsScheduled: false };
}

public static class MessageReferenceRules
{
    public static bool IsValidReply(Guid conversationId, Message? target)
        => target is { IsScheduled: false }
            && target.ConversationId == conversationId;
}
