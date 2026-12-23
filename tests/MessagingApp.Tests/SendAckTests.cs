using System.Text.Json;
using MessagingApp.Api.Data;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Hubs;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using MessagingApp.Tests.Characterization;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;
using static MessagingApp.Tests.Characterization.CharacterizationData;

namespace MessagingApp.Tests;

// F-07 / T3.5 / ADR-0003: a send is acknowledged only when it is stored, and a retry with the
// same client message ID never stores or announces a second message. ChatHub runs with the real
// services on EF InMemory and the in-memory message store.
public class SendAckTests
{
    private readonly MessagingDbContext _db = CreateContext();
    private readonly InMemoryMessageStore _store = new();
    private readonly ConnectionRegistry _registry = new();
    private readonly RecordingHubClients _clients = new("caller");
    private readonly Mock<IPushNotificationService> _push = new();
    private readonly User _alice;
    private readonly User _bob;
    private readonly Guid _conversationId;

    public SendAckTests()
    {
        _alice = AddUser(_db, "Alice");
        _bob = AddUser(_db, "Bob");
        _conversationId = AddOneToOne(_db, _alice, _bob).Id;
        _registry.AddConnection(_bob.Id, "Bob-phone");
    }

    private MessageService Messages => new(_store.Context, _db, _push.Object, NullLogger<MessageService>.Instance);

    private ChatHub Hub(User user, string device = "phone") => new(
        Messages,
        new ConversationService(_db, Messages, NullLogger<ConversationService>.Instance),
        Mock.Of<IUserService>(),
        Mock.Of<IGroupService>(),
        _db,
        _registry,
        new MessageDeliveryService(
            Messages,
            new ConversationService(_db, Messages, NullLogger<ConversationService>.Instance),
            _registry,
            NullLogger<MessageDeliveryService>.Instance),
        NullLogger<ChatHub>.Instance)
    {
        Context = new FakeHubCallerContext($"{user.DisplayName}-{device}", user.Id),
        Clients = _clients,
        Groups = new RecordingGroupManager(),
    };

    private SendMessageRequest Text(string? clientMessageId = "client-1", Guid? conversationId = null, string content = "hi")
        => new() { ConversationId = conversationId ?? _conversationId, Content = content, TempId = clientMessageId };

    private int BobUnread
        => _db.UserConversations.Single(uc => uc.ConversationId == _conversationId && uc.UserId == _bob.Id).UnreadCount;

    [Fact]
    public async Task Send_ReturnsTheStoredMessageAsAcknowledgement()
    {
        var ack = await Hub(_alice).SendMessage(Text());

        var stored = Assert.Single(_store.All());
        Assert.Equal(new SendAck("client-1", stored.Id, SendAck.Sent, ack.CreatedAt, null), ack);
        Assert.Equal(stored.CreatedAt, ack.CreatedAt!.Value, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task SendMedia_ReturnsTheAcknowledgement()
    {
        var ack = await Hub(_alice).SendMediaMessage(
            _conversationId, "https://media.giphy.com/media/x/giphy.gif", "gif", null, null, null, "client-gif");

        Assert.Equal(("client-gif", SendAck.Sent, Assert.Single(_store.All()).Id), (ack.ClientMessageId, ack.Status, ack.MessageId));
    }

    [Fact]
    public async Task RetryAfterALostAck_ReturnsTheSameMessageAndAnnouncesItOnlyToTheSender()
    {
        var first = await Hub(_alice).SendMessage(Text());
        _clients.Sends.Clear();

        var retry = await Hub(_alice, "new-connection").SendMessage(Text());

        Assert.Equal(first.MessageId, retry.MessageId);
        Assert.Equal(SendAck.Sent, retry.Status);
        Assert.Equal(1, _store.Count);
        Assert.Equal(1, BobUnread);
        var sent = Assert.Single(_clients.Sends);
        Assert.Equal(("caller", "MessageSent"), (sent.Target, sent.Method));
        _push.Verify(p => p.SendToUsersAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<PushNotificationPayload>()), Times.Once);
    }

    [Fact]
    public async Task RetryAfterAFailedInsert_StoresTheMessageOnce()
    {
        _store.FailNextInsert = new TimeoutException("MongoDB is away");
        var failed = await Hub(_alice).SendMessage(Text());
        var storedAfterFailure = _store.Count;

        var retry = await Hub(_alice).SendMessage(Text());

        Assert.Equal(new SendAck("client-1", null, SendAck.Failed, null, SendAckErrors.ServerError), failed);
        Assert.Equal(0, storedAfterFailure);
        Assert.Equal(SendAck.Sent, retry.Status);
        Assert.Equal(1, _store.Count);
        Assert.Equal(1, BobUnread);
    }

    [Fact]
    public async Task ConcurrentRetry_WithTheUniqueIndex_StoresOneMessage()
    {
        _store.UniqueClientMessageId = true;
        SendAck? overtaking = null;
        // The second attempt completes after the first one has looked for a stored message.
        _store.OnNextFindRead = async () => overtaking = await Hub(_alice, "new-connection").SendMessage(Text());

        var overtaken = await Hub(_alice).SendMessage(Text());

        Assert.Equal(1, _store.Count);
        Assert.Equal(SendAck.Sent, overtaken.Status);
        Assert.Equal(overtaking!.MessageId, overtaken.MessageId);
        Assert.Equal(1, BobUnread);
        Assert.Single(_clients.Method("ReceiveMessage"));
    }

    [Fact]
    public async Task FailureAfterTheInsert_IsStillAcknowledgedAsSent()
    {
        var group = AddGroup(_db, _alice);
        AddMember(_db, group, _bob);
        _clients.FailingConnections.Add($"group:conversation:{group.ConversationId}");

        var ack = await Hub(_alice).SendMessage(Text(conversationId: group.ConversationId));

        Assert.Empty(_clients.Method("GroupMessageSent"));
        Assert.Equal((SendAck.Sent, Assert.Single(_store.All()).Id), (ack.Status, ack.MessageId));
        Assert.Empty(_clients.Method("MessageError"));
    }

    [Fact]
    public async Task SqlFailureRightAfterTheInsert_IsStillAcknowledgedAsSent()
    {
        // The push step is the first thing that runs once the message is stored.
        _push
            .Setup(p => p.SendToUsersAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<PushNotificationPayload>()))
            .Callback(() => _db.Dispose())
            .ReturnsAsync(0);

        var ack = await Hub(_alice).SendMessage(Text());

        Assert.Equal((SendAck.Sent, Assert.Single(_store.All()).Id), (ack.Status, ack.MessageId));
        Assert.Empty(_clients.Method("MessageError"));
        Assert.Equal(ack.MessageId, Assert.IsType<MessageDto>(Assert.Single(_clients.Method("MessageSent")).Arg()).Id);
    }

    [Fact]
    public async Task RefusedSends_FailWithAStableCode()
    {
        var group = AddGroup(_db, _alice, whoCanSendMessage: "OnlyAdmins");
        AddMember(_db, group, _bob);
        var badReply = Text("client-reply");
        badReply.ReplyToMessageId = "temp_1";
        var badMedia = Text("client-media");
        badMedia.MediaUrl = "https://example.com/x.png";

        var acks = new[]
        {
            await Hub(_alice).SendMessage(Text("client-unknown", Guid.NewGuid())),
            await Hub(_bob).SendMessage(Text("client-muted", group.ConversationId)),
            await Hub(_alice).SendMessage(badReply),
            await Hub(_alice).SendMessage(badMedia),
        };

        Assert.Equal(
            new[]
            {
                new SendAck("client-unknown", null, SendAck.Failed, null, SendAckErrors.NotFound),
                new SendAck("client-muted", null, SendAck.Failed, null, SendAckErrors.Forbidden),
                new SendAck("client-reply", null, SendAck.Failed, null, SendAckErrors.InvalidRequest),
                new SendAck("client-media", null, SendAck.Failed, null, SendAckErrors.InvalidRequest),
            },
            acks);
        // Older clients read the event, not the result.
        Assert.Equal(acks.Length, _clients.Method("MessageError").Count(s => s.Target == "caller"));
        Assert.Equal(0, _store.Count);
    }

    [Fact]
    public async Task TheSameKey_FromAnotherSender_IsAnotherMessage()
    {
        var fromAlice = await Hub(_alice).SendMessage(Text());
        var fromBob = await Hub(_bob).SendMessage(Text());

        Assert.Equal(2, _store.Count);
        Assert.NotEqual(fromAlice.MessageId, fromBob.MessageId);
    }

    [Fact]
    public async Task TheSameKey_InAnotherConversation_IsRefusedInsteadOfLost()
    {
        var other = AddOneToOne(_db, _alice, AddUser(_db, "Carol")).Id;
        await Hub(_alice).SendMessage(Text());

        var reused = await Hub(_alice).SendMessage(Text(conversationId: other));

        Assert.Equal((SendAck.Failed, SendAckErrors.InvalidRequest), (reused.Status, reused.Error));
        Assert.Equal(1, _store.Count);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task SendsWithoutAKey_AreNeverTakenForRetries(string? key)
    {
        _store.UniqueClientMessageId = true;

        await Hub(_alice).SendMessage(Text(key, content: "one"));
        var second = await Hub(_alice).SendMessage(Text(key, content: "two"));

        Assert.Equal(SendAck.Sent, second.Status);
        Assert.Equal(2, _store.Count);
    }

    [Fact]
    public void WireFormat_OfTheAcknowledgement()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var at = new DateTime(2026, 12, 22, 1, 2, 3, DateTimeKind.Utc);

        Assert.Equal(
            """{"clientMessageId":"c","messageId":"m","status":"sent","createdAt":"2026-12-22T01:02:03Z","error":null}""",
            JsonSerializer.Serialize(new SendAck("c", "m", SendAck.Sent, at, null), options));
        Assert.DoesNotContain("isRetry", JsonSerializer.Serialize(new MessageDto { IsRetry = true }, options));
    }
}
