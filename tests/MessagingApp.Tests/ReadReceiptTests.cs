using MessagingApp.Api.Controllers;
using MessagingApp.Api.Data;
using MessagingApp.Api.Hubs;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using MessagingApp.Tests.Characterization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;
using static MessagingApp.Tests.Characterization.CharacterizationData;

namespace MessagingApp.Tests;

// F-06 / T3.4: read receipts follow the reader's privacy setting, and unread state belongs to
// one user. ChatHub runs with the real services on EF InMemory and the in-memory message store.
public class ReadReceiptTests
{
    private readonly MessagingDbContext _db = CreateContext();
    private readonly InMemoryMessageStore _store = new();
    private readonly ConnectionRegistry _registry = new();
    private readonly RecordingHubClients _clients = new("caller");
    private readonly User _alice;
    private readonly User _bob;
    private readonly User _carol;
    private readonly User _private;

    public ReadReceiptTests()
    {
        _alice = AddUser(_db, "Alice");
        _bob = AddUser(_db, "Bob");
        _carol = AddUser(_db, "Carol");
        _private = AddUser(_db, "Priya", showReadReceipts: false);
        foreach (var user in new[] { _alice, _bob, _carol, _private })
        {
            _registry.AddConnection(user.Id, $"{user.DisplayName}-phone");
        }
    }

    private MessageService Messages
        => new(_store.Context, _db, Mock.Of<IPushNotificationService>(), NullLogger<MessageService>.Instance);

    private ConversationService Conversations => new(_db, Messages, NullLogger<ConversationService>.Instance);

    private ChatHub Hub(User user, string device = "phone") => new(
        Messages,
        Conversations,
        Mock.Of<IUserService>(),
        Mock.Of<IGroupService>(),
        _db,
        _registry,
        null!, // no test here sends or forwards
        NullLogger<ChatHub>.Instance)
    {
        Context = new FakeHubCallerContext($"{user.DisplayName}-{device}", user.Id),
        Clients = _clients,
        Groups = new RecordingGroupManager(),
    };

    // A conversation of the given type where Alice sends and the readers receive.
    private Guid GivenConversation(string type, params User[] readers)
    {
        if (type == "OneToOne")
        {
            return AddOneToOne(_db, _alice, readers.Single()).Id;
        }

        var group = AddGroup(_db, _alice, type: type, name: $"{type}-{Guid.NewGuid():N}");
        if (type == "Channel")
        {
            _db.Channels.Add(new Channel { Id = group.Id });
        }

        foreach (var reader in readers)
        {
            if (type == "Group")
            {
                AddMember(_db, group, reader);
                continue;
            }

            _db.UserChannels.Add(new UserChannel { ChannelId = group.Id, UserId = reader.Id });
            _db.UserConversations.Add(new UserConversation { ConversationId = group.ConversationId, UserId = reader.Id });
        }

        _db.SaveChanges();
        return group.ConversationId;
    }

    private async Task<Message> GivenUnreadMessageAsync(Guid conversationId, DateTime? createdAt = null)
    {
        var message = NewMessage(conversationId, _alice.Id, createdAt: createdAt);
        message.GroupId = _db.Groups.Where(g => g.ConversationId == conversationId).Select(g => (Guid?)g.Id).SingleOrDefault();
        message.Status = "delivered";
        _store.Seed(message);
        foreach (var userId in _db.UserConversations
            .Where(uc => uc.ConversationId == conversationId && uc.UserId != _alice.Id)
            .Select(uc => uc.UserId)
            .ToList())
        {
            await Conversations.IncrementUnreadCountAsync(conversationId, userId);
        }

        return message;
    }

    private int Unread(Guid conversationId, User user)
        => _db.UserConversations.Single(uc => uc.ConversationId == conversationId && uc.UserId == user.Id).UnreadCount;

    private Task ReadAsync(User user, bool wholeConversation, Message message, string device = "phone")
        => wholeConversation
            ? Hub(user, device).MarkConversationAsRead(message.ConversationId)
            : Hub(user, device).MessageRead(message.Id, message.ConversationId);

    public static TheoryData<string, bool> Paths => new()
    {
        { "OneToOne", true }, { "OneToOne", false },
        { "Group", true }, { "Group", false },
        { "Channel", true }, { "Channel", false },
    };

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task Read_WithReceiptsOn_ClearsUnreadAndTellsTheOthers(string type, bool wholeConversation)
    {
        var message = await GivenUnreadMessageAsync(GivenConversation(type, _bob));

        await ReadAsync(_bob, wholeConversation, message);

        Assert.Equal(0, Unread(message.ConversationId, _bob));
        Assert.Equal("read", _store.Get(message.Id).Status);
        Assert.Single(_clients.Method("MessageViewersUpdated"));
        Assert.Single(_clients.To($"user:{_alice.Id}"));
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task Read_WithReceiptsOff_ClearsUnreadWithoutAnyEvent(string type, bool wholeConversation)
    {
        var message = await GivenUnreadMessageAsync(GivenConversation(type, _private));

        await ReadAsync(_private, wholeConversation, message);

        Assert.Equal(0, Unread(message.ConversationId, _private));
        Assert.Empty(await Messages.GetUnreadMessagesAsync(message.ConversationId, _private.Id));
        Assert.Empty(_clients.Sends);
        Assert.Equal("delivered", _store.Get(message.Id).Status);
    }

    [Theory]
    [InlineData("OneToOne", 0)]
    [InlineData("Group", 1)]
    [InlineData("Channel", 1)]
    public async Task Read_WithReceiptsOff_IsNotVisibleInTheMessage(string type, int viewCount)
    {
        var message = await GivenUnreadMessageAsync(GivenConversation(type, _private));

        await Hub(_private).MarkConversationAsRead(message.ConversationId);

        var seenByAlice = Assert.Single(await Messages.GetConversationMessagesAsync(message.ConversationId, _alice.Id));
        Assert.Empty(seenByAlice.ViewedBy);
        Assert.Equal(viewCount, seenByAlice.ViewCount);
        Assert.Null(seenByAlice.ReadAt);
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task RepeatedRead_OnAnotherDevice_IsCountedAndSentOnce(string type, bool wholeConversation)
    {
        var message = await GivenUnreadMessageAsync(GivenConversation(type, _bob));
        _registry.AddConnection(_bob.Id, "Bob-laptop");
        await ReadAsync(_bob, wholeConversation, message);
        var sent = _clients.Sends.Count;
        // The group broadcast can be read before the unread count is raised (F-27).
        await Conversations.IncrementUnreadCountAsync(message.ConversationId, _bob.Id);

        await ReadAsync(_bob, wholeConversation, message, "laptop");

        Assert.Equal(sent, _clients.Sends.Count);
        Assert.Equal(0, Unread(message.ConversationId, _bob));
        Assert.Equal(1, _store.Get(message.Id).ViewCount);
    }

    [Fact]
    public async Task TwoDevicesReadingAtTheSameTime_SendOneSetOfEvents()
    {
        var message = await GivenUnreadMessageAsync(GivenConversation("OneToOne", _bob));
        // The phone's read lands after the laptop has loaded the message but before it stores its own.
        _store.OnNextFindRead = () => Messages.MarkMessagesReadAsync(new[] { message.Id }, message.ConversationId, _bob.Id);

        await Hub(_bob, "laptop").MessageRead(message.Id, message.ConversationId);

        Assert.Empty(_clients.Sends);
        Assert.Equal(1, _store.Get(message.Id).ViewCount);
        Assert.Equal(new[] { _bob.Id }, _store.Get(message.Id).ViewedBy);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GroupMembers_ReadIndependentlyInEitherOrder(bool bobFirst)
    {
        var message = await GivenUnreadMessageAsync(GivenConversation("Group", _bob, _carol));
        var (first, second) = bobFirst ? (_bob, _carol) : (_carol, _bob);

        await Hub(first).MarkConversationAsRead(message.ConversationId);

        Assert.Equal(0, Unread(message.ConversationId, first));
        Assert.Equal(1, Unread(message.ConversationId, second));
        Assert.Single(await Messages.GetUnreadMessagesAsync(message.ConversationId, second.Id));

        await Hub(second).MarkConversationAsRead(message.ConversationId);

        Assert.Equal(0, Unread(message.ConversationId, second));
        Assert.Equal(new[] { first.Id, second.Id }, _store.Get(message.Id).ViewedBy);
        Assert.Equal(2, _clients.Method("MessageViewersUpdated").Count());
    }

    [Fact]
    public async Task MismatchedConversation_ChangesNothingAndSendsNothing()
    {
        var message = await GivenUnreadMessageAsync(GivenConversation("OneToOne", _bob));
        var other = await GivenUnreadMessageAsync(GivenConversation("Group", _bob, _carol));

        await Hub(_bob).MessageRead(message.Id, other.ConversationId);
        var bulk = await Messages.MarkMessagesReadAsync(new[] { message.Id }, other.ConversationId, _bob.Id);

        Assert.False(bulk!.ShouldBroadcast);
        Assert.Empty(_clients.Sends);
        Assert.Empty(_store.Get(message.Id).ViewedBy!);
        Assert.Equal(1, Unread(message.ConversationId, _bob));
        Assert.Equal(1, Unread(other.ConversationId, _bob));
    }

    [Fact]
    public async Task OwnMessage_IsNotAReceipt()
    {
        var message = await GivenUnreadMessageAsync(GivenConversation("OneToOne", _bob));

        await Hub(_alice).MessageRead(message.Id, message.ConversationId);

        Assert.Empty(_clients.Sends);
        Assert.Equal("delivered", _store.Get(message.Id).Status);
    }

    [Fact]
    public async Task GroupHistoryFromBeforeJoining_IsNotUnread()
    {
        var conversationId = GivenConversation("Group", _bob);
        await GivenUnreadMessageAsync(conversationId, DateTime.UtcNow.AddDays(-1));
        var recent = await GivenUnreadMessageAsync(conversationId);

        var unread = await Messages.GetUnreadMessagesAsync(conversationId, _bob.Id);

        Assert.Equal(recent.Id, Assert.Single(unread).Id);
    }

    [Fact]
    public async Task LateDelivery_DoesNotUndoARead()
    {
        var message = await GivenUnreadMessageAsync(GivenConversation("OneToOne", _bob));
        await Hub(_bob).MarkConversationAsRead(message.ConversationId);

        Assert.False(await Messages.UpdateMessageStatusAsync(message.Id, "delivered"));

        Assert.Equal("read", _store.Get(message.Id).Status);
    }

    // ---- channel view endpoint ------------------------------------------------------

    private readonly List<string> _broadcasts = new();

    private Task<IActionResult> ViewAsync(User user, Guid channelId, string postId)
    {
        var proxy = new Mock<IClientProxy>();
        proxy
            .Setup(p => p.SendCoreAsync(It.IsAny<string>(), It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
            .Callback((string method, object?[] _, CancellationToken _) => _broadcasts.Add(method))
            .Returns(Task.CompletedTask);
        var hub = new Mock<IHubContext<ChatHub>>();
        hub.Setup(h => h.Clients.Group(It.IsAny<string>())).Returns(proxy.Object);
        var evictor = new ConversationGroupEvictor(
            new RecordingHubContext(new RecordingGroupManager()), _registry, NullLogger<ConversationGroupEvictor>.Instance);
        var controller = new ChannelsController(
            new ChannelService(_db, Messages, evictor, NullLogger<ChannelService>.Instance), hub.Object, _registry)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
                {
                    User = new FakeHubCallerContext("http", user.Id).User!,
                },
            },
        };
        return controller.TrackView(channelId, postId);
    }

    [Fact]
    public async Task ChannelView_IsSentOnceAndOnlyForReadersWithReceiptsOn()
    {
        var post = await GivenUnreadMessageAsync(GivenConversation("Channel", _bob, _private));

        Assert.IsType<OkObjectResult>(await ViewAsync(_private, post.GroupId!.Value, post.Id));
        Assert.Empty(_broadcasts);

        Assert.IsType<OkObjectResult>(await ViewAsync(_bob, post.GroupId.Value, post.Id));
        Assert.IsType<OkObjectResult>(await ViewAsync(_bob, post.GroupId.Value, post.Id));
        Assert.Equal(new[] { "PostViewed" }, _broadcasts);
        Assert.Equal(2, _store.Get(post.Id).ViewCount);
    }

    [Fact]
    public async Task ChannelView_OfAPostInAnotherConversation_IsRefused()
    {
        var post = await GivenUnreadMessageAsync(GivenConversation("Channel", _bob));
        var elsewhere = await GivenUnreadMessageAsync(GivenConversation("OneToOne", _bob));

        Assert.IsType<BadRequestObjectResult>(await ViewAsync(_bob, post.GroupId!.Value, elsewhere.Id));

        Assert.Empty(_broadcasts);
        Assert.Empty(_store.Get(elsewhere.Id).ViewedBy!);
    }
}
