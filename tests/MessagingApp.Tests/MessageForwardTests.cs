using System.Security.Claims;
using MessagingApp.Api.Controllers;
using MessagingApp.Api.Data;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Hubs;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using MessagingApp.Tests.Characterization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;
using static MessagingApp.Tests.Characterization.CharacterizationData;

namespace MessagingApp.Tests;

// T3.10, F-14 and HUB-ERRORS-IN-WEB: REST and both hub methods forward with the same checks, delivery
// and unread counts, and a refused command says so in its result. The real services run on EF
// InMemory and the in-memory message store.
public class MessageForwardTests
{
    private readonly MessagingDbContext _db = CreateContext();
    private readonly InMemoryMessageStore _store = new();
    private readonly ConnectionRegistry _registry = new();
    private readonly RecordingHubClients _clients = new("caller");
    private readonly User _alice;
    private readonly User _bob;
    private readonly User _carol;
    private readonly Conversation _source;
    private readonly Group _team;
    private readonly Message _original;

    public MessageForwardTests()
    {
        _alice = AddUser(_db, "Alice");
        _bob = AddUser(_db, "Bob");
        _carol = AddUser(_db, "Carol");
        _source = AddOneToOne(_db, _alice, _bob);
        _team = AddGroup(_db, _alice);
        AddMember(_db, _team, _bob);
        AddMember(_db, _team, _carol);
        _original = _store.Seed(NewMessage(_source.Id, _bob.Id, "look"));
        _registry.AddConnection(_carol.Id, "carol-phone");
    }

    private MessageService Messages => new(_store.Context, _db, Mock.Of<IPushNotificationService>(), NullLogger<MessageService>.Instance);

    private ConversationService Conversations => new(_db, Messages, NullLogger<ConversationService>.Instance);

    private MessageDeliveryService Delivery => new(Messages, Conversations, _registry, NullLogger<MessageDeliveryService>.Instance);

    private ChatHub Hub(User user) => new(
        Messages, Conversations, Mock.Of<IUserService>(), Mock.Of<IGroupService>(), _db, _registry, Delivery, NullLogger<ChatHub>.Instance)
    {
        Context = new FakeHubCallerContext("caller", user.Id),
        Clients = _clients,
        Groups = new RecordingGroupManager(),
    };

    private MessagesController Rest(User user) => new(
        Messages, Conversations, Delivery, new RecordingHubContext(new RecordingGroupManager(), _clients), NullLogger<MessagesController>.Instance)
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())], "Test")),
            },
        },
    };

    // True when the path reports a refusal.
    private async Task<bool> ForwardAsync(string path, User user, Guid target, string? messageId = null)
    {
        messageId ??= _original.Id;
        switch (path)
        {
            case "hub one":
                return await Hub(user).ForwardMessage(messageId, target.ToString()) != null;
            case "hub many":
                return (await Hub(user).ForwardMessages(messageId, [target.ToString()], null)).Error != null;
            default:
                var result = await Rest(user).ForwardMessage(messageId, new ForwardMessageRequest { ConversationIds = [target] });
                return result is not OkObjectResult { Value: List<MessageDto> { Count: > 0 } };
        }
    }

    private List<Message> Forwarded => _store.All().Where(m => m.Id != _original.Id).ToList();

    private int Unread(User user)
        => _db.UserConversations.Single(uc => uc.ConversationId == _team.ConversationId && uc.UserId == user.Id).UnreadCount;

    [Theory]
    [InlineData("hub one")]
    [InlineData("hub many")]
    [InlineData("rest")]
    public async Task EveryPath_DeliversLikeASend(string path)
    {
        Assert.False(await ForwardAsync(path, _alice, _team.ConversationId));

        var stored = Assert.Single(Forwarded);
        Assert.Equal(("look", true, _alice.Id), (stored.Content, stored.IsForwarded, stored.SenderId));
        Assert.Equal([_carol.Id], stored.DeliveredTo);
        Assert.Equal("delivered", stored.Status);
        Assert.Equal((0, 1, 1), (Unread(_alice), Unread(_bob), Unread(_carol)));
        var sender = path == "rest" ? $"user:{_alice.Id}" : "caller";
        Assert.Equal(
            [
                ($"group:conversation:{_team.ConversationId}", "GroupMessageSent"),
                (sender, "MessageSent"),
                ($"user:{_carol.Id}", "ReceiveMessage"),
                (sender, "MessageStatusUpdated"),
            ],
            _clients.Sends.Select(s => (s.Target, s.Method)));
    }

    [Theory]
    [InlineData("hub one")]
    [InlineData("hub many")]
    [InlineData("rest")]
    public async Task EveryPath_RefusesTheSameForwards(string path)
    {
        var channel = AddGroup(_db, _carol, type: "Channel", name: "News");
        AddMember(_db, channel, _alice);
        var deleted = NewMessage(_source.Id, _bob.Id, "gone");
        deleted.IsDeletedForEveryone = true;
        _store.Seed(deleted);
        var system = NewMessage(_source.Id, _bob.Id, "Bob joined");
        system.IsSystemMessage = true;
        _store.Seed(system);
        var before = _store.Count;

        Assert.True(await ForwardAsync(path, _alice, channel.ConversationId)); // only admins may post
        Assert.True(await ForwardAsync(path, _alice, Guid.NewGuid()));
        Assert.True(await ForwardAsync(path, _carol, _team.ConversationId)); // cannot read the original
        Assert.True(await ForwardAsync(path, _alice, _team.ConversationId, deleted.Id));
        Assert.True(await ForwardAsync(path, _alice, _team.ConversationId, system.Id));

        Assert.Equal(before, _store.Count);
        Assert.All(_clients.Sends, s => Assert.Equal("MessageError", s.Method));
    }

    [Fact]
    public async Task ARefusedTarget_DoesNotStopTheOthers_AndIsNamed()
    {
        var channel = AddGroup(_db, _carol, type: "Channel", name: "News");
        AddMember(_db, channel, _alice);

        var result = await Hub(_alice).ForwardMessages(
            _original.Id, [channel.ConversationId.ToString(), _team.ConversationId.ToString()], "see this");

        Assert.Equal([channel.ConversationId.ToString()], result.Refused);
        Assert.Equal("Message not forwarded to 1 of 2 conversations", result.Error);
        Assert.Equal(["see this", "look"], Forwarded.Select(m => m.Content));
        Assert.All(Forwarded, m => Assert.Equal(_team.ConversationId, m.ConversationId));
    }

    // Otherwise another attempt would post again to the conversations that already have the message.
    [Fact]
    public async Task ATargetThatFails_IsTheOnlyOneNamed()
    {
        var second = AddOneToOne(_db, _alice, _carol).Id;
        var messages = new Mock<IMessageService>();
        messages.Setup(m => m.GetMessageByIdAsync(_original.Id)).Returns(() => Messages.GetMessageByIdAsync(_original.Id));
        messages.Setup(m => m.CanAccessConversationAsync(_alice.Id, _source.Id)).ReturnsAsync(true);
        messages.Setup(m => m.CreateMessageAsync(_alice.Id, It.IsAny<SendMessageRequest>()))
            .Returns((Guid sender, SendMessageRequest request) => request.ConversationId == second
                ? throw new TimeoutException("MongoDB")
                : Messages.CreateMessageAsync(sender, request));
        var delivery = new MessageDeliveryService(messages.Object, Conversations, _registry, NullLogger<MessageDeliveryService>.Instance);

        var outcome = await delivery.ForwardAsync(_clients, _clients.Caller, _alice.Id, _original.Id, [second, _team.ConversationId], null);

        Assert.Equal([second], outcome.Refused);
        Assert.True(outcome.Failed);
        Assert.Equal(_team.ConversationId, Assert.Single(outcome.Messages).ConversationId);
    }

    [Fact]
    public async Task RefusedCommands_SaySoInTheResult_AndAcceptedOnesReturnNull()
    {
        var hub = Hub(_carol);
        Assert.Equal("Cannot edit message", await hub.EditMessage(_original.Id, "x"));
        Assert.Equal("Cannot delete message", await hub.DeleteMessage(_original.Id, false));
        Assert.Equal("Cannot add reaction", await hub.AddReaction(_original.Id, "+1"));
        Assert.Equal("Cannot remove reaction", await hub.RemoveReaction(_original.Id, "+1"));
        Assert.Equal(4, _clients.Method("MessageError").Count());

        hub = Hub(_bob);
        Assert.Null(await hub.EditMessage(_original.Id, "new"));
        Assert.Null(await hub.AddReaction(_original.Id, "+1"));
        Assert.Null(await hub.RemoveReaction(_original.Id, "+1"));
        for (var i = 0; i < 10; i++)
        {
            Assert.Null(await hub.AddReaction(_original.Id, $"e{i}"));
        }

        Assert.Equal("You can add at most 10 reactions to a message", await hub.AddReaction(_original.Id, "one more"));
        Assert.Null(await hub.AddReaction(_original.Id, "e0")); // takes it back
        Assert.Null(await hub.DeleteMessage(_original.Id, false));
    }
}
