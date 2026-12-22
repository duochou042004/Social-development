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

// F-35: a ban also closes the access that a channel subscription gives. The real services run
// on EF InMemory and the in-memory message store.
public class ChannelBanTests
{
    private readonly MessagingDbContext _db = CreateContext();
    private readonly InMemoryMessageStore _store = new();
    private readonly RecordingGroupManager _signalRGroups = new();
    private readonly ConnectionRegistry _registry = new();
    private readonly User _owner;
    private readonly User _member;
    private readonly Group _channel;

    public ChannelBanTests()
    {
        _owner = AddUser(_db, "Olivia");
        _member = AddUser(_db, "Mia");
        _channel = AddGroup(_db, _owner, type: "Channel", name: "News");
        _db.Channels.Add(new Channel { Id = _channel.Id, SubscriberCount = 2 });
        AddMember(_db, _channel, _member);
        AddSubscription();
    }

    private MessageService Messages
        => new(_store.Context, _db, Mock.Of<IPushNotificationService>(), NullLogger<MessageService>.Instance);

    private ConversationGroupEvictor Evictor
        => new(new RecordingHubContext(_signalRGroups), _registry, NullLogger<ConversationGroupEvictor>.Instance);

    private GroupService Groups => new(_db, Messages, Evictor, NullLogger<GroupService>.Instance);

    private ChannelService Channels => new(_db, Messages, Evictor, NullLogger<ChannelService>.Instance);

    private int SubscriberCount => _db.Channels.Single(c => c.Id == _channel.Id).SubscriberCount;

    private int ConversationRows
        => _db.UserConversations.Count(uc => uc.ConversationId == _channel.ConversationId && uc.UserId == _member.Id);

    private bool IsSubscribed => _db.UserChannels.Any(uc => uc.ChannelId == _channel.Id && uc.UserId == _member.Id);

    private void AddSubscription()
    {
        _db.UserChannels.Add(new UserChannel { ChannelId = _channel.Id, UserId = _member.Id, NotificationSetting = "All" });
        _db.SaveChanges();
    }

    private async Task BanAsync()
        => Assert.True(await Groups.BanMemberAsync(_channel.Id, _owner.Id, _member.Id, new MuteGroupMemberRequest()));

    [Fact]
    public async Task Ban_EndsTheSubscriptionAndAllAccess()
    {
        var post = _store.Seed(NewMessage(_channel.ConversationId, _owner.Id, "secret"));
        var own = _store.Seed(NewMessage(_channel.ConversationId, _member.Id, "mine"));
        Assert.True(await Messages.CanAccessConversationAsync(_member.Id, _channel.ConversationId));

        await BanAsync();

        Assert.False(await Messages.CanAccessConversationAsync(_member.Id, _channel.ConversationId));
        Assert.Empty(await Messages.GetConversationMessagesAsync(_channel.ConversationId, _member.Id));
        Assert.Null(await Messages.AddReactionAsync(post.Id, _member.Id, "+1"));
        Assert.False(await Messages.DeleteMessageAsync(own.Id, _member.Id, true));
        Assert.False(IsSubscribed);
        Assert.Equal(1, SubscriberCount);
        Assert.Equal(0, ConversationRows);
    }

    // A subscription row left by a ban from before the fix.
    [Fact]
    public async Task ASubscriptionRowNextToABan_GivesNoAccess()
    {
        var post = _store.Seed(NewMessage(_channel.ConversationId, _owner.Id, "secret"));
        await BanAsync();
        if (!IsSubscribed) AddSubscription();

        Assert.False(await Messages.CanAccessConversationAsync(_member.Id, _channel.ConversationId));
        Assert.Null(await Channels.TrackViewAsync(_channel.Id, post.Id, _member.Id));
        Assert.False(await Channels.SubscribeAsync(_channel.Id, _member.Id));
    }

    [Fact]
    public async Task ABannedMember_CannotSubscribeAgain()
    {
        await BanAsync();

        Assert.False(await Channels.SubscribeAsync(_channel.Id, _member.Id));

        Assert.False(IsSubscribed);
        Assert.Equal(0, ConversationRows);
        Assert.Equal(1, SubscriberCount);
    }

    // Unbanning restores the conversation row, which is unique per user and conversation.
    [Fact]
    public async Task AnUnbannedMember_CanSubscribeAgainWithOneConversationRow()
    {
        await BanAsync();
        Assert.True(await Groups.UnbanMemberAsync(_channel.Id, _owner.Id, _member.Id));
        Assert.True(await Messages.CanAccessConversationAsync(_member.Id, _channel.ConversationId));

        Assert.True(await Channels.SubscribeAsync(_channel.Id, _member.Id));

        Assert.True(IsSubscribed);
        Assert.Equal(1, ConversationRows);
        Assert.Equal(2, SubscriberCount);
    }

    [Fact]
    public async Task BanningAMemberWhoIsNotSubscribed_KeepsTheSubscriberCount()
    {
        _db.UserChannels.RemoveRange(_db.UserChannels);
        _db.SaveChanges();

        await BanAsync();

        Assert.Equal(2, SubscriberCount);
    }

    [Fact]
    public async Task Ban_TakesTheSubscribersOpenConnectionsOutOfTheConversation()
    {
        var groupName = ChatHub.GetSignalRGroupName(_channel.ConversationId);
        _registry.AddConnection(_member.Id, "conn-1");
        await _signalRGroups.AddToGroupAsync("conn-1", groupName);

        await BanAsync();

        Assert.False(_signalRGroups.Contains(groupName, "conn-1"));
    }
}
