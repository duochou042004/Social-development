using MessagingApp.Api.Data;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using MessagingApp.Tests.Characterization;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;
using static MessagingApp.Tests.Characterization.CharacterizationData;

namespace MessagingApp.Tests;

// T3.10, F-17, D-53: a new channel post is pushed to the channel's subscribers.
public class ChannelPushTests
{
    private readonly MessagingDbContext _db = CreateContext();
    private readonly InMemoryMessageStore _store = new();
    private readonly List<string> _pushed = [];
    private readonly User _owner;
    private readonly Group _channel;

    public ChannelPushTests()
    {
        _owner = AddUser(_db, "Owner");
        _channel = AddGroup(_db, _owner, type: "Channel", name: "News");
        _db.Channels.Add(new Channel { Id = _channel.Id });
        _db.SaveChanges();
    }

    private MessageService Messages
    {
        get
        {
            var push = new Mock<IPushNotificationService>();
            push.Setup(p => p.SendToUsersAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<PushNotificationPayload>()))
                .Callback((IEnumerable<Guid> users, PushNotificationPayload _)
                    => _pushed.AddRange(users.Select(id => _db.Users.Single(u => u.Id == id).DisplayName)))
                .ReturnsAsync(1);
            return new MessageService(_store.Context, _db, push.Object, NullLogger<MessageService>.Instance);
        }
    }

    private static ConversationGroupEvictor Evictor
        => new(new RecordingHubContext(new RecordingGroupManager()), new ConnectionRegistry(), NullLogger<ConversationGroupEvictor>.Instance);

    private User Subscribe(string name, string setting = "All", DateTime? mutedUntil = null, bool inConversation = true, User? user = null)
    {
        user ??= AddUser(_db, name);
        _db.UserChannels.Add(new UserChannel { ChannelId = _channel.Id, UserId = user.Id, NotificationSetting = setting, MutedUntil = mutedUntil });
        if (inConversation && !_db.UserConversations.Any(uc => uc.UserId == user.Id))
        {
            _db.UserConversations.Add(new UserConversation { Id = Guid.NewGuid(), UserId = user.Id, ConversationId = _channel.ConversationId });
        }

        _db.SaveChanges();
        return user;
    }

    private SendMessageRequest Post(params Guid[] mentions)
        => new() { ConversationId = _channel.ConversationId, Content = "news", Mentions = [.. mentions] };

    [Fact]
    public async Task APost_IsPushedByTheSettingsOfSubscribersAndMembers()
    {
        Subscribe("All");
        Subscribe("None", "None");
        var mentioned = Subscribe("Mentioned", "MentionOnly");
        Subscribe("NotMentioned", "MentionOnly");
        Subscribe("Muted", mutedUntil: DateTime.UtcNow.AddHours(1));
        Subscribe("MuteOver", mutedUntil: DateTime.UtcNow.AddHours(-1));
        var both = AddUser(_db, "MemberToo");
        AddMember(_db, _channel, both);
        Subscribe("MemberToo", user: both);
        var quiet = AddUser(_db, "QuietMemberToo");
        AddMember(_db, _channel, quiet, notificationLevel: "None");
        Subscribe("QuietMemberToo", user: quiet);
        Subscribe("Poster", user: _owner);

        await Messages.CreateMessageAsync(_owner.Id, Post(mentioned.Id));

        Assert.Equal(["All", "MemberToo", "Mentioned", "MuteOver"], _pushed.Order());
    }

    // Rows that a ban, a removal or (before D-58) an unsubscribe can leave behind.
    [Fact]
    public async Task APost_IsNotPushedToBannedUsersOrPeopleWhoLeft()
    {
        var banned = Subscribe("Banned");
        AddMember(_db, _channel, banned, isBanned: true);
        Subscribe("Removed", inConversation: false);
        var unsubscribed = AddUser(_db, "UnsubscribedMember");
        AddMember(_db, _channel, unsubscribed);
        _db.UserConversations.RemoveRange(_db.UserConversations.Where(uc => uc.UserId == unsubscribed.Id));
        _db.SaveChanges();

        await Messages.CreateMessageAsync(_owner.Id, Post());

        Assert.Empty(_pushed);
    }

    // D-58: the member keeps the conversation, so the member setting is what stops the push.
    [Fact]
    public async Task AMemberWhoUnsubscribes_GetsNoPushUntilTheyAskForItAgain()
    {
        var member = AddUser(_db, "Member");
        AddMember(_db, _channel, member, notificationLevel: "MentionOnly");
        Subscribe("Member", user: member);
        AddMember(_db, _channel, AddUser(_db, "NeverSubscribed"));
        var channels = new ChannelService(_db, Messages, Evictor, NullLogger<ChannelService>.Instance);

        Assert.True(await channels.UnsubscribeAsync(_channel.Id, member.Id));
        await Messages.CreateMessageAsync(_owner.Id, Post(member.Id));
        Assert.Equal(["NeverSubscribed"], _pushed);

        _pushed.Clear();
        Assert.True(await channels.SubscribeAsync(_channel.Id, member.Id));
        await Messages.CreateMessageAsync(_owner.Id, Post());
        Assert.Equal(["Member", "NeverSubscribed"], _pushed.Order());
    }

    // Only "None" is reset by subscribing; another level is the member's own choice.
    [Fact]
    public async Task Subscribing_KeepsTheMentionOnlySettingOfAMember()
    {
        var member = AddUser(_db, "Member");
        AddMember(_db, _channel, member, notificationLevel: "MentionOnly");
        var channels = new ChannelService(_db, Messages, Evictor, NullLogger<ChannelService>.Instance);

        Assert.True(await channels.SubscribeAsync(_channel.Id, member.Id));
        await Messages.CreateMessageAsync(_owner.Id, Post());

        Assert.Empty(_pushed);
    }

    [Fact]
    public async Task AScheduledPost_IsPushedOnceWhenItIsPublished()
    {
        Subscribe("Reader");
        var post = await Messages.CreateScheduledMessageAsync(_owner.Id, Post(), DateTime.UtcNow.AddMinutes(-1));
        Assert.Empty(_pushed);

        Assert.True(await Messages.PublishScheduledMessageAsync(post.Id));
        Assert.False(await Messages.PublishScheduledMessageAsync(post.Id));

        Assert.Equal(["Reader"], _pushed);
    }
}
