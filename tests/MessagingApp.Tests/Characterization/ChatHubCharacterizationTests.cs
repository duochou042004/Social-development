using MessagingApp.Api.Data;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Hubs;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;
using static MessagingApp.Tests.Characterization.CharacterizationData;

namespace MessagingApp.Tests.Characterization;

// Characterization tests for ChatHub send, read and forward (T1.3, F-21). The hub
// is called directly with mocked services, the real ConnectionRegistry, and
// recording SignalR clients/groups. Known defects are skipped tests whose Skip
// text names the finding.
public class ChatHubCharacterizationTests
{
    private const string CallerConnection = "conn-alice";

    private readonly MessagingDbContext _db = CreateContext();
    private readonly Mock<IMessageService> _messages = new();
    private readonly Mock<IConversationService> _conversations = new();
    private readonly Mock<IUserService> _users = new();
    private readonly Mock<IGroupService> _groups = new();
    private readonly ConnectionRegistry _registry = new();
    private readonly RecordingHubClients _clients = new(CallerConnection);
    private readonly RecordingGroupManager _groupManager = new();
    private readonly User _alice;
    private readonly User _bob;
    private readonly User _carol;
    private readonly List<SendMessageRequest> _created = new();

    public ChatHubCharacterizationTests()
    {
        _alice = AddUser(_db, "Alice");
        _bob = AddUser(_db, "Bob");
        _carol = AddUser(_db, "Carol");
        _registry.AddConnection(_alice.Id, CallerConnection);

        _messages
            .Setup(m => m.CreateMessageAsync(It.IsAny<Guid>(), It.IsAny<SendMessageRequest>()))
            .ReturnsAsync((Guid sender, SendMessageRequest request) =>
            {
                _created.Add(request);
                return new MessageDto
                {
                    Id = $"msg-{_created.Count}",
                    ConversationId = request.ConversationId,
                    SenderId = sender,
                    Content = request.Content,
                    Type = request.Type,
                    Status = "sent",
                    Mentions = request.Mentions.Distinct().ToList(),
                    IsForwarded = request.IsForwarded,
                    CreatedAt = DateTime.UtcNow,
                };
            });
        _messages
            .Setup(m => m.GetPendingMessagesForUserAsync(It.IsAny<Guid>()))
            .ReturnsAsync(new List<MessageDto>());
    }

    private ChatHub Hub(Guid? userId = null, string connectionId = CallerConnection) => new(
        _messages.Object,
        _conversations.Object,
        _users.Object,
        _groups.Object,
        _db,
        _registry,
        NullLogger<ChatHub>.Instance)
    {
        Context = new FakeHubCallerContext(connectionId, userId ?? _alice.Id),
        Clients = _clients,
        Groups = _groupManager,
    };

    private ConversationDto GivenConversation(string type, params User[] participants)
    {
        var conversation = new ConversationDto
        {
            Id = Guid.NewGuid(),
            Type = type,
            Participants = participants.Select(Participant).ToList(),
        };
        _conversations
            .Setup(c => c.GetConversationByIdAsync(conversation.Id, It.IsAny<Guid>()))
            .ReturnsAsync(conversation);
        return conversation;
    }

    private static string GroupName(Guid conversationId) => $"conversation:{conversationId}";

    private static object? Prop(object? payload, string name)
        => payload?.GetType().GetProperty(name)?.GetValue(payload);

    // ---- SendMessage --------------------------------------------------------------

    [Fact]
    public async Task SendMessage_OneToOne_OnlineRecipient_IsDeliveredAndTheSenderIsTold()
    {
        var conversation = GivenConversation("OneToOne", _alice, _bob);
        _registry.AddConnection(_bob.Id, "conn-bob");

        await Hub().SendMessage(new SendMessageRequest { ConversationId = conversation.Id, Content = "hi" });

        Assert.Equal(
            new[]
            {
                ("caller", "MessageSent"),
                ($"user:{_bob.Id}", "ReceiveMessage"),
                ("caller", "MessageStatusUpdated"),
            },
            _clients.Sends.Select(s => (s.Target, s.Method)));
        var received = Assert.IsType<MessageDto>(_clients.Method("ReceiveMessage").Single().Arg());
        Assert.Equal("delivered", received.Status);
        Assert.Equal("delivered", Prop(_clients.Method("MessageStatusUpdated").Single().Arg(), "Status"));

        _messages.Verify(m => m.CreateMessageAsync(_alice.Id, It.IsAny<SendMessageRequest>()), Times.Once);
        _messages.Verify(m => m.UpdateMessageStatusAsync("msg-1", "delivered"), Times.Once);
        _messages.Verify(m => m.MarkDeliveredAsync("msg-1", _bob.Id), Times.Once);
        _conversations.Verify(c => c.IncrementUnreadCountAsync(conversation.Id, _bob.Id), Times.Once);
        _conversations.Verify(c => c.IncrementUnreadCountAsync(conversation.Id, _alice.Id), Times.Never);
    }

    [Fact]
    public async Task SendMessage_OfflineRecipient_GetsUnreadBumpButNoDeliveryBookkeeping()
    {
        var conversation = GivenConversation("OneToOne", _alice, _bob);

        await Hub().SendMessage(new SendMessageRequest { ConversationId = conversation.Id, Content = "hi" });

        Assert.Equal(new[] { ("caller", "MessageSent") }, _clients.Sends.Select(s => (s.Target, s.Method)));
        _conversations.Verify(c => c.IncrementUnreadCountAsync(conversation.Id, _bob.Id), Times.Once);
        _messages.Verify(m => m.UpdateMessageStatusAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        _messages.Verify(m => m.MarkDeliveredAsync(It.IsAny<string>(), It.IsAny<Guid>()), Times.Never);
    }

    [Theory]
    [InlineData("Group", "GroupMessageSent")]
    [InlineData("Channel", "ChannelPostPublished")]
    public async Task SendMessage_GroupOrChannel_BroadcastsToTheConversationGroupBeforeConfirming(string type, string groupEvent)
    {
        var conversation = GivenConversation(type, _alice, _bob, _carol);
        _registry.AddConnection(_bob.Id, "conn-bob");

        await Hub().SendMessage(new SendMessageRequest { ConversationId = conversation.Id, Content = "news" });

        var first = _clients.Sends[0];
        Assert.Equal(("group:" + GroupName(conversation.Id), groupEvent), (first.Target, first.Method));
        Assert.Equal(conversation.Id, first.Arg(0));
        Assert.Equal("caller", _clients.Sends[1].Target);
        Assert.Equal("MessageSent", _clients.Sends[1].Method);
        Assert.Single(_clients.Method("ReceiveMessage"));
        _conversations.Verify(c => c.IncrementUnreadCountAsync(conversation.Id, _bob.Id), Times.Once);
        _conversations.Verify(c => c.IncrementUnreadCountAsync(conversation.Id, _carol.Id), Times.Once);
    }

    [Fact]
    public async Task SendMessage_UnknownConversation_CreatesNothing()
    {
        await Hub().SendMessage(new SendMessageRequest { ConversationId = Guid.NewGuid(), Content = "lost" });

        _messages.Verify(m => m.CreateMessageAsync(It.IsAny<Guid>(), It.IsAny<SendMessageRequest>()), Times.Never);
    }

    [Fact]
    public async Task SendMessage_WhenCreateFails_SendsMessageErrorToTheCallerOnly()
    {
        var conversation = GivenConversation("OneToOne", _alice, _bob);
        _registry.AddConnection(_bob.Id, "conn-bob");
        _messages
            .Setup(m => m.CreateMessageAsync(It.IsAny<Guid>(), It.IsAny<SendMessageRequest>()))
            .ThrowsAsync(new UnauthorizedAccessException());

        await Hub().SendMessage(new SendMessageRequest { ConversationId = conversation.Id, Content = "x" });

        var error = Assert.Single(_clients.Sends);
        Assert.Equal(("caller", "MessageError", (object?)"Failed to send message"), (error.Target, error.Method, error.Arg()));
    }

    [Fact]
    public async Task SendMessage_WithoutUserClaim_DoesNothing()
    {
        var conversation = GivenConversation("OneToOne", _alice, _bob);
        var hub = Hub();
        hub.Context = new FakeHubCallerContext(CallerConnection, null);

        await hub.SendMessage(new SendMessageRequest { ConversationId = conversation.Id, Content = "x" });

        Assert.Empty(_clients.Sends);
        _messages.Verify(m => m.CreateMessageAsync(It.IsAny<Guid>(), It.IsAny<SendMessageRequest>()), Times.Never);
    }

    [Fact]
    public async Task SendMessage_RecipientSendThrows_SkipsDeliveryAndKeepsTheOtherConnections()
    {
        var conversation = GivenConversation("OneToOne", _alice, _bob);
        _registry.AddConnection(_bob.Id, "conn-bob");
        _clients.FailingConnections.Add($"user:{_bob.Id}");

        await Hub().SendMessage(new SendMessageRequest { ConversationId = conversation.Id, Content = "hi" });

        // T3.2: a failed send cannot tell which connection is gone; only its own disconnect removes it.
        Assert.True(_registry.IsOnline(_bob.Id));
        Assert.DoesNotContain(_clients.Sends, s => s.Method == "MessageError");
        _messages.Verify(m => m.MarkDeliveredAsync(It.IsAny<string>(), It.IsAny<Guid>()), Times.Never);
        _conversations.Verify(c => c.IncrementUnreadCountAsync(conversation.Id, _bob.Id), Times.Once);
    }

    [Fact]
    public async Task SendMessage_Mentions_NotifyOnlineMentionedUsersExceptTheSenderWithATruncatedPreview()
    {
        var conversation = GivenConversation("Group", _alice, _bob, _carol);
        _registry.AddConnection(_bob.Id, "conn-bob");
        var content = new string('a', 150);

        await Hub().SendMessage(new SendMessageRequest
        {
            ConversationId = conversation.Id,
            Content = content,
            Mentions = new List<Guid> { _bob.Id, _alice.Id, _carol.Id },
        });

        var mention = Assert.Single(_clients.Method("MentionReceived"));
        Assert.Equal($"user:{_bob.Id}", mention.Target);
        var payload = mention.Arg();
        Assert.Equal(new string('a', 140) + "…", Prop(payload, "Preview"));
        Assert.Equal("Alice", Prop(payload, "FromDisplayName"));
        Assert.Equal("Group", Prop(payload, "ConversationType"));
        Assert.Equal("msg-1", Prop(payload, "MessageId"));
    }

    [Fact]
    public async Task OnConnected_JoinsEveryConversationGroupOfTheUser()
    {
        var alicesConversation = AddOneToOne(_db, _alice, _bob);
        var bobsOnly = AddOneToOne(_db, _bob, _carol);

        await Hub(_alice.Id, "conn-alice-2").OnConnectedAsync();

        Assert.True(_groupManager.Contains(GroupName(alicesConversation.Id), "conn-alice-2"));
        Assert.False(_groupManager.Contains(GroupName(bobsOnly.Id), "conn-alice-2"));
        Assert.True(_registry.RemoveConnection(_alice.Id, "conn-alice-2"));
    }

    // ---- connections (T3.2, F-08) -------------------------------------------------

    [Fact]
    public async Task SecondConnection_DoesNotReplaceTheFirst_AndEventsGoToTheUser()
    {
        var conversation = GivenConversation("OneToOne", _alice, _bob);
        await Hub(_bob.Id, "bob-tab-1").OnConnectedAsync();
        await Hub(_bob.Id, "bob-tab-2").OnConnectedAsync();
        await Hub(_bob.Id, "bob-tab-2").OnDisconnectedAsync(null);
        _clients.Sends.Clear();

        await Hub().SendMessage(new SendMessageRequest { ConversationId = conversation.Id, Content = "hi" });

        Assert.Equal($"user:{_bob.Id}", _clients.Method("ReceiveMessage").Single().Target);
        _messages.Verify(m => m.MarkDeliveredAsync("msg-1", _bob.Id), Times.Once);
    }

    [Fact]
    public async Task OldConnectionDisconnectingAfterReconnect_KeepsTheUserOnline()
    {
        await Hub(_bob.Id, "bob-old").OnConnectedAsync();
        await Hub(_bob.Id, "bob-new").OnConnectedAsync();

        await Hub(_bob.Id, "bob-old").OnDisconnectedAsync(null);

        Assert.True(_registry.IsOnline(_bob.Id));
        await Hub(_bob.Id, "bob-new").OnDisconnectedAsync(null);
        Assert.False(_registry.IsOnline(_bob.Id));
    }

    [Fact]
    public async Task NotifyLogout_RemovesOnlyTheCallingConnection()
    {
        _registry.AddConnection(_bob.Id, "bob-phone");
        _registry.AddConnection(_bob.Id, "bob-laptop");

        await Hub(_bob.Id, "bob-laptop").NotifyLogout();

        Assert.True(_registry.IsOnline(_bob.Id));
        Assert.False(_registry.RemoveConnection(_bob.Id, "bob-laptop"));
    }

    // ---- read ---------------------------------------------------------------------

    [Fact]
    public async Task MessageRead_MarksTheMessageAndBroadcastsViewersAndReadStatus()
    {
        var conversation = GivenConversation("OneToOne", _alice, _bob);
        _registry.AddConnection(_bob.Id, "conn-bob");
        _messages
            .Setup(m => m.MarkMessageReadAsync("msg-9", conversation.Id, _alice.Id))
            .ReturnsAsync(new ReadReceiptResult(conversation.Id, Changed: true, MayBroadcast: true));

        await Hub().MessageRead("msg-9", conversation.Id);

        _conversations.Verify(c => c.ResetUnreadCountAsync(conversation.Id, _alice.Id), Times.Once);
        Assert.Equal(
            new[]
            {
                ("group:" + GroupName(conversation.Id), "MessageViewersUpdated"),
                ($"user:{_bob.Id}", "MessageStatusUpdated"),
            },
            _clients.Sends.Select(s => (s.Target, s.Method)));
        var viewers = _clients.Sends[0].Arg();
        Assert.Equal(_alice.Id, Prop(viewers, "ViewerId"));
        Assert.Equal("Alice", Prop(viewers, "ViewerDisplayName"));
        Assert.Equal(new[] { "msg-9" }, Prop(viewers, "MessageIds"));
        var status = _clients.Sends[1].Arg();
        Assert.Equal("msg-9", Prop(status, "MessageId"));
        Assert.Equal("read", Prop(status, "Status"));
    }

    [Fact]
    public async Task MessageRead_SendsNothingWhenTheConversationIsNotFound()
    {
        var conversationId = Guid.NewGuid();
        _messages
            .Setup(m => m.MarkMessageReadAsync("msg-9", conversationId, _alice.Id))
            .ReturnsAsync(new ReadReceiptResult(conversationId, Changed: true, MayBroadcast: true));

        await Hub().MessageRead("msg-9", conversationId);

        Assert.Empty(_clients.Sends);
    }

    [Fact]
    public async Task MarkConversationAsRead_PromotesSentToDeliveredMarksEachReadResetsUnreadAndBroadcasts()
    {
        var conversation = GivenConversation("OneToOne", _alice, _bob);
        _registry.AddConnection(_bob.Id, "conn-bob");
        _messages
            .Setup(m => m.GetUnreadMessagesAsync(conversation.Id, _alice.Id))
            .ReturnsAsync(new List<MessageDto>
            {
                new() { Id = "m-sent", Status = "sent", SenderId = _bob.Id },
                new() { Id = "m-delivered", Status = "delivered", SenderId = _bob.Id },
            });

        _messages
            .Setup(m => m.MarkMessagesReadAsync(It.IsAny<IReadOnlyCollection<string>>(), conversation.Id, _alice.Id))
            .ReturnsAsync(new ReadReceiptResult(conversation.Id, Changed: true, MayBroadcast: true));

        await Hub().MarkConversationAsRead(conversation.Id);

        _messages.Verify(m => m.UpdateMessageStatusAsync("m-sent", "delivered"), Times.Once);
        _messages.Verify(m => m.UpdateMessageStatusAsync("m-delivered", It.IsAny<string>()), Times.Never);
        _messages.Verify(m => m.MarkMessagesReadAsync(new[] { "m-sent", "m-delivered" }, conversation.Id, _alice.Id), Times.Once);
        _conversations.Verify(c => c.ResetUnreadCountAsync(conversation.Id, _alice.Id), Times.Once);
        Assert.Equal(
            new[]
            {
                ($"user:{_bob.Id}", "MessageStatusUpdated"),
                ("group:" + GroupName(conversation.Id), "MessageViewersUpdated"),
                ($"user:{_bob.Id}", "ConversationMarkedAsRead"),
            },
            _clients.Sends.Select(s => (s.Target, s.Method)));
        Assert.Equal(new[] { "m-sent", "m-delivered" }, Prop(_clients.Sends[2].Arg(), "MessageIds"));
    }

    [Fact]
    public async Task MarkConversationAsRead_WithNothingUnread_SendsNothingButResetsTheUnreadCount()
    {
        var conversation = GivenConversation("OneToOne", _alice, _bob);
        _messages
            .Setup(m => m.GetUnreadMessagesAsync(conversation.Id, _alice.Id))
            .ReturnsAsync(new List<MessageDto>());

        await Hub().MarkConversationAsRead(conversation.Id);

        Assert.Empty(_clients.Sends);
        _conversations.Verify(c => c.ResetUnreadCountAsync(conversation.Id, _alice.Id), Times.Once);
    }

    // ---- forward ------------------------------------------------------------------

    private MessageDto GivenOriginal(Guid conversationId, bool accessible = true)
    {
        var original = new MessageDto
        {
            Id = "orig-1",
            ConversationId = conversationId,
            SenderId = _bob.Id,
            Content = "look",
            Type = "image",
            MediaUrl = "/api/media/a",
            ThumbnailUrl = "/api/media/a/thumb",
            Metadata = new MessageMetadataDto { Width = 10, Height = 20, FileName = "a.png", AlbumId = "album", AlbumIndex = 1, AlbumTotal = 2 },
        };
        _messages.Setup(m => m.GetMessageByIdAsync("orig-1")).ReturnsAsync(original);
        _messages.Setup(m => m.CanAccessConversationAsync(_alice.Id, conversationId)).ReturnsAsync(accessible);
        return original;
    }

    [Fact]
    public async Task ForwardMessage_ErrorPaths_ReportAndCreateNothing()
    {
        var source = Guid.NewGuid();
        var hub = Hub();

        await hub.ForwardMessage("missing", Guid.NewGuid().ToString());
        GivenOriginal(source, accessible: false);
        await hub.ForwardMessage("orig-1", Guid.NewGuid().ToString());
        GivenOriginal(source);
        await hub.ForwardMessage("orig-1", "not-a-guid");
        await hub.ForwardMessage("orig-1", Guid.NewGuid().ToString());

        Assert.Equal(
            new object?[] { "Message not found", "Cannot forward this message", "Invalid conversation ID", "Conversation not found" },
            _clients.Method("MessageError").Select(s => s.Arg()));
        Assert.Empty(_created);
    }

    [Fact]
    public async Task ForwardMessage_CopiesContentAndMetadataWithoutAlbumFieldsAndUsesTheSendPath()
    {
        GivenOriginal(Guid.NewGuid());
        var target = GivenConversation("OneToOne", _alice, _carol);
        _registry.AddConnection(_carol.Id, "conn-carol");

        await Hub().ForwardMessage("orig-1", target.Id.ToString());

        var request = Assert.Single(_created);
        Assert.Equal(target.Id, request.ConversationId);
        Assert.True(request.IsForwarded);
        Assert.Equal(("look", "image", "/api/media/a", "/api/media/a/thumb"), (request.Content, request.Type, request.MediaUrl, request.ThumbnailUrl));
        Assert.Equal((10, 20, "a.png"), (request.Metadata!.Width, request.Metadata.Height, request.Metadata.FileName));
        Assert.Null(request.Metadata.AlbumId);
        Assert.Null(request.Metadata.AlbumIndex);
        Assert.Null(request.ReplyToMessageId);
        _messages.Verify(m => m.MarkDeliveredAsync("msg-1", _carol.Id), Times.Once);
        _conversations.Verify(c => c.IncrementUnreadCountAsync(target.Id, _carol.Id), Times.Once);
    }

    [Fact]
    public async Task ForwardMessages_WithNoTargets_ReportsAnError()
    {
        await Hub().ForwardMessages("orig-1", new List<string>(), null);

        Assert.Equal("Select at least one conversation", Assert.Single(_clients.Method("MessageError")).Arg());
    }

    [Fact]
    public async Task ForwardMessages_PostsTheCommentFirstSkipsBadTargetsAndDeliversToOnlineRecipients()
    {
        GivenOriginal(Guid.NewGuid());
        var target = GivenConversation("OneToOne", _alice, _carol);
        _registry.AddConnection(_carol.Id, "conn-carol");

        await Hub().ForwardMessages(
            "orig-1",
            new List<string> { "not-a-guid", Guid.NewGuid().ToString(), target.Id.ToString(), target.Id.ToString() },
            "  see this  ");

        Assert.Equal(2, _created.Count);
        Assert.Equal(("see this", "text", false), (_created[0].Content, _created[0].Type, _created[0].IsForwarded));
        Assert.Equal(("look", true), (_created[1].Content, _created[1].IsForwarded));
        Assert.Equal(2, _clients.Method("ReceiveMessage").Count(s => s.Target == $"user:{_carol.Id}"));
        Assert.Equal(2, _clients.Method("MessageSent").Count());
        _conversations.Verify(c => c.IncrementUnreadCountAsync(target.Id, _carol.Id), Times.Exactly(2));
        _messages.Verify(m => m.UpdateMessageStatusAsync(It.IsAny<string>(), "delivered"), Times.Exactly(2));
        Assert.Empty(_clients.Method("MessageError"));
    }

    // ---- known defects (skipped; remove Skip when the finding is fixed) ----------

    [Fact]
    public async Task SendMessage_MentionOfANonParticipant_IsNotDelivered()
    {
        var conversation = GivenConversation("OneToOne", _alice, _bob);
        _registry.AddConnection(_carol.Id, "conn-carol");

        await Hub().SendMessage(new SendMessageRequest
        {
            ConversationId = conversation.Id,
            Content = "private text",
            Mentions = new List<Guid> { _carol.Id },
        });

        Assert.Empty(_clients.Method("MentionReceived"));
    }

    [Fact]
    public async Task MessageRead_WhenTheReadIsRejected_BroadcastsNothing()
    {
        var conversation = GivenConversation("OneToOne", _alice, _bob);
        _registry.AddConnection(_bob.Id, "conn-bob");
        _messages.Setup(m => m.MarkMessageReadAsync("other-conversation-msg", conversation.Id, _alice.Id)).ReturnsAsync((ReadReceiptResult?)null);

        await Hub().MessageRead("other-conversation-msg", conversation.Id);

        Assert.Empty(_clients.Sends);
    }

    [Fact(Skip = "F-07: SendMessage returns silently when the conversation is not found (T3.5, ADR-0003)")]
    public async Task SendMessage_UnknownConversation_ReportsAnErrorToTheCaller()
    {
        await Hub().SendMessage(new SendMessageRequest { ConversationId = Guid.NewGuid(), Content = "lost" });

        Assert.Single(_clients.Method("MessageError"));
    }

    [Fact(Skip = "F-13: hub calls skip SendMessageRequest validation ([StringLength(5000)] on Content) (T3.6)")]
    public async Task SendMessage_ContentLongerThan5000Characters_IsRejected()
    {
        var conversation = GivenConversation("OneToOne", _alice, _bob);

        await Hub().SendMessage(new SendMessageRequest { ConversationId = conversation.Id, Content = new string('x', 5001) });

        // Only the rejection is asserted; how the caller is told (MessageError,
        // HubException or a hub filter) is a T3.6 decision.
        Assert.Empty(_created);
    }

    [Fact(Skip = "F-14: ForwardMessages bumps unread only for online recipients and never calls MarkDeliveredAsync (T3.10)")]
    public async Task ForwardMessages_BookkeepingMatchesSendMessage()
    {
        GivenOriginal(Guid.NewGuid());
        var target = GivenConversation("Group", _alice, _bob, _carol);
        _registry.AddConnection(_carol.Id, "conn-carol");

        await Hub().ForwardMessages("orig-1", new List<string> { target.Id.ToString() }, null);

        _conversations.Verify(c => c.IncrementUnreadCountAsync(target.Id, _bob.Id), Times.Once);
        _conversations.Verify(c => c.IncrementUnreadCountAsync(target.Id, _carol.Id), Times.Once);
        _messages.Verify(m => m.MarkDeliveredAsync("msg-1", _carol.Id), Times.Once);
    }
}
