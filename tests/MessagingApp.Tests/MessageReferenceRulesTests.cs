using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using Xunit;

namespace MessagingApp.Tests;

public class MessageReferenceRulesTests
{
    [Fact]
    public void IsValidReply_AcceptsMessageFromSameConversation()
    {
        var conversationId = Guid.NewGuid();
        var target = new Message { ConversationId = conversationId };

        Assert.True(MessageReferenceRules.IsValidReply(conversationId, target));
    }

    [Fact]
    public void IsValidReply_RejectsMessageFromAnotherConversation()
    {
        var target = new Message { ConversationId = Guid.NewGuid() };

        Assert.False(MessageReferenceRules.IsValidReply(Guid.NewGuid(), target));
    }

    [Fact]
    public void IsValidReply_RejectsMissingMessage()
        => Assert.False(MessageReferenceRules.IsValidReply(Guid.NewGuid(), null));

    [Fact]
    public void IsValidReply_RejectsUnpublishedScheduledMessage()
    {
        var conversationId = Guid.NewGuid();
        var target = new Message
        {
            ConversationId = conversationId,
            IsScheduled = true,
        };

        Assert.False(MessageReferenceRules.IsValidReply(conversationId, target));
    }
}

public class MessageVisibilityRulesTests
{
    [Fact]
    public void IsPublished_RejectsScheduledMessage()
        => Assert.False(MessageVisibilityRules.IsPublished(new Message { IsScheduled = true }));

    [Fact]
    public void IsPublished_AcceptsNormalMessage()
        => Assert.True(MessageVisibilityRules.IsPublished(new Message()));
}
