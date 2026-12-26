using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using MessagingApp.Tests.Characterization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;
using static MessagingApp.Tests.Characterization.CharacterizationData;

namespace MessagingApp.Tests;

// T3.3 (F-05): taking a user's connections out of a conversation's SignalR group.
public class ConversationGroupEvictorTests
{
    private readonly ConnectionRegistry _registry = new();
    private readonly Mock<IGroupManager> _groups = new();
    private readonly Guid _user = Guid.NewGuid();
    private readonly Guid _conversation = Guid.NewGuid();

    // With the Redis backplane, removing a connection of a crashed node waits 30 s for an
    // acknowledgement and then throws. Neither may reach or stall the caller, and the
    // user's other connections must still be removed.
    [Fact]
    public async Task FailedOrUnansweredRemovals_DoNotThrowStallOrStopTheOthers()
    {
        foreach (var connection in new[] { "broken", "silent", "ok" })
        {
            _registry.AddConnection(_user, connection);
        }

        Setup("broken").ThrowsAsync(new IOException("backplane down"));
        Setup("silent").Returns(new TaskCompletionSource().Task);
        Setup("ok").Returns(Task.CompletedTask);
        var evictor = new ConversationGroupEvictor(
            new RecordingHubContext(_groups.Object), _registry, NullLogger<ConversationGroupEvictor>.Instance)
        {
            AckTimeout = TimeSpan.FromMilliseconds(50),
        };

        await evictor.EvictAsync(_conversation, [_user]).WaitAsync(TimeSpan.FromSeconds(10));

        foreach (var connection in new[] { "broken", "silent", "ok" })
        {
            _groups.Verify(g => g.RemoveFromGroupAsync(connection, $"conversation:{_conversation}", It.IsAny<CancellationToken>()), Times.Once);
        }
    }

    [Fact]
    public async Task Unsubscribe_TakesTheSubscribersOpenConnectionsOutOfTheChannelGroup()
    {
        using MessagingDbContext db = CreateContext();
        var owner = AddUser(db, "Olivia");
        var subscriber = AddUser(db, "Sam");
        var group = AddGroup(db, owner, type: "Channel");
        db.Channels.Add(new Channel { Id = group.Id });
        await db.SaveChangesAsync();
        var groups = new RecordingGroupManager();
        var service = new ChannelService(
            db,
            Mock.Of<IMessageService>(),
            new ConversationGroupEvictor(new RecordingHubContext(groups), _registry, NullLogger<ConversationGroupEvictor>.Instance),
            NullLogger<ChannelService>.Instance);
        Assert.True(await service.SubscribeAsync(group.Id, subscriber.Id));
        var name = $"conversation:{group.ConversationId}";
        foreach (var (user, connection) in new[] { (subscriber, "phone"), (subscriber, "laptop"), (owner, "owner") })
        {
            _registry.AddConnection(user.Id, connection);
            await groups.AddToGroupAsync(connection, name);
        }

        Assert.True(await service.UnsubscribeAsync(group.Id, subscriber.Id));

        Assert.False(groups.Contains(name, "phone"));
        Assert.False(groups.Contains(name, "laptop"));
        Assert.True(groups.Contains(name, "owner"));
    }

    // D-58: an approved member keeps access without the subscription, so the conversation must stay too.
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public async Task Unsubscribe_LeavesTheConversationOnlyToAnActiveMember(bool isApproved, bool isBanned, bool stays)
    {
        using MessagingDbContext db = CreateContext();
        var member = AddUser(db, "Max");
        var group = AddGroup(db, AddUser(db, "Olivia"), type: "Channel");
        var channel = new Channel { Id = group.Id, SubscriberCount = 2 };
        db.Channels.Add(channel);
        AddMember(db, group, member, isApproved: isApproved, isBanned: isBanned);
        db.UserChannels.Add(new UserChannel { ChannelId = group.Id, UserId = member.Id });
        if (!db.UserConversations.Any(uc => uc.UserId == member.Id))
        {
            db.UserConversations.Add(new UserConversation { UserId = member.Id, ConversationId = group.ConversationId });
        }

        await db.SaveChangesAsync();
        var groups = new RecordingGroupManager();
        var name = $"conversation:{group.ConversationId}";
        _registry.AddConnection(member.Id, "phone");
        await groups.AddToGroupAsync("phone", name);
        var service = new ChannelService(
            db,
            Mock.Of<IMessageService>(),
            new ConversationGroupEvictor(new RecordingHubContext(groups), _registry, NullLogger<ConversationGroupEvictor>.Instance),
            NullLogger<ChannelService>.Instance);

        Assert.True(await service.UnsubscribeAsync(group.Id, member.Id));

        Assert.Equal(stays, groups.Contains(name, "phone"));
        Assert.Equal(stays, db.UserConversations.Any(uc => uc.UserId == member.Id));
        Assert.Equal(stays, db.ActiveUserConversations.Any(uc => uc.UserId == member.Id));
        Assert.False(db.UserChannels.Any(uc => uc.UserId == member.Id));
        Assert.Equal(1, channel.SubscriberCount);
    }

    private Moq.Language.Flow.ISetup<IGroupManager, Task> Setup(string connection)
        => _groups.Setup(g => g.RemoveFromGroupAsync(connection, It.IsAny<string>(), It.IsAny<CancellationToken>()));
}
