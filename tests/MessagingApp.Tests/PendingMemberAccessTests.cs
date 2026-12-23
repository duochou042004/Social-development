using MessagingApp.Api.Data;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Hubs;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using MessagingApp.Tests.Characterization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;
using static MessagingApp.Tests.Characterization.CharacterizationData;

namespace MessagingApp.Tests;

// F-34: a member who is waiting for approval (UserGroup row with IsApproved = false) has no
// access to the group until an administrator approves them. The real services run on EF
// InMemory and the in-memory message store.
public class PendingMemberAccessTests
{
    private readonly MessagingDbContext _db = CreateContext();
    private readonly InMemoryMessageStore _store = new();
    private readonly Mock<IPushNotificationService> _push = new();
    private readonly List<Guid> _pushed = new();
    private readonly RecordingGroupManager _signalRGroups = new();
    private readonly ConnectionRegistry _registry = new();
    private readonly User _owner;
    private readonly User _member;
    private readonly User _pending;
    private readonly Group _group;
    private readonly Group _channel;

    public PendingMemberAccessTests()
    {
        _push
            .Setup(p => p.SendToUsersAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<PushNotificationPayload>()))
            .Callback((IEnumerable<Guid> users, PushNotificationPayload _) => _pushed.AddRange(users))
            .ReturnsAsync(1);
        _owner = AddUser(_db, "Olivia");
        _member = AddUser(_db, "Mia");
        _pending = AddUser(_db, "Pia");
        _group = AddGroup(_db, _owner);
        AddMember(_db, _group, _member);
        AddMember(_db, _group, _pending, isApproved: false);
        _channel = AddGroup(_db, _owner, type: "Channel", name: "News");
        _db.Channels.Add(new Channel { Id = _channel.Id, SubscriberCount = 1 });
        AddMember(_db, _channel, _pending, role: "Admin", isApproved: false);
    }

    private MessageService Messages => new(_store.Context, _db, _push.Object, NullLogger<MessageService>.Instance);

    private ConversationGroupEvictor Evictor
        => new(new RecordingHubContext(_signalRGroups), _registry, NullLogger<ConversationGroupEvictor>.Instance);

    private GroupService Groups => new(_db, Messages, Evictor, NullLogger<GroupService>.Instance);

    private ChannelService Channels => new(_db, Messages, Evictor, NullLogger<ChannelService>.Instance);

    private ConversationService Conversations => new(_db, Messages, NullLogger<ConversationService>.Instance);

    private UserGroup Membership(User user, Group? group = null)
        => _db.UserGroups.Single(ug => ug.GroupId == (group ?? _group).Id && ug.UserId == user.Id);

    private bool HasConversationRow(User user)
        => _db.UserConversations.Any(uc => uc.ConversationId == _group.ConversationId && uc.UserId == user.Id);

    // A pending member whose role was raised before the fix.
    private void MakePendingAnAdmin()
    {
        Membership(_pending).Role = "Admin";
        _db.SaveChanges();
    }

    private string AddInvite(bool requireApproval = true)
    {
        _db.GroupSettings.Single(s => s.GroupId == _group.Id).RequireApprovalToJoin = requireApproval;
        var link = new GroupInviteLink { GroupId = _group.Id, CreatedById = _owner.Id, Token = Guid.NewGuid().ToString("N") };
        _db.GroupInviteLinks.Add(link);
        _db.SaveChanges();
        return link.Token;
    }

    // ---- messages -----------------------------------------------------------------

    [Fact]
    public async Task PendingMember_CannotReadOrReactToGroupMessages()
    {
        var message = _store.Seed(NewMessage(_group.ConversationId, _owner.Id, "secret"));

        Assert.False(await Messages.CanAccessConversationAsync(_pending.Id, _group.ConversationId));
        Assert.Empty(await Messages.GetConversationMessagesAsync(_group.ConversationId, _pending.Id));
        Assert.Null(await Messages.AddReactionAsync(message.Id, _pending.Id, "+1"));

        Assert.True(await Messages.CanAccessConversationAsync(_member.Id, _group.ConversationId));
        Assert.Single(await Messages.GetConversationMessagesAsync(_group.ConversationId, _member.Id));
    }

    [Fact]
    public async Task PendingMember_CannotSendToTheGroup()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Messages.CreateMessageAsync(
            _pending.Id, new SendMessageRequest { ConversationId = _group.ConversationId, Content = "hi" }));

        Assert.Equal(0, _store.Count);
        Assert.True(await Messages.CanSendMessageAsync(_member.Id, _group.ConversationId));
    }

    [Fact]
    public async Task PendingMember_GetsNoPushAndCannotBeMentioned()
    {
        var message = await Messages.CreateMessageAsync(_owner.Id, new SendMessageRequest
        {
            ConversationId = _group.ConversationId,
            Content = "secret",
            Mentions = [_pending.Id, _member.Id],
        });

        Assert.Equal([_member.Id], _pushed);
        Assert.Equal([_member.Id], message.Mentions);
    }

    // ---- channels -----------------------------------------------------------------

    [Fact]
    public async Task PendingMemberOfAChannel_CannotReadOrPost_ButASubscriberStillReads()
    {
        Assert.False(await Messages.CanAccessConversationAsync(_pending.Id, _channel.ConversationId));
        Assert.False(await Messages.CanSendMessageAsync(_pending.Id, _channel.ConversationId));
        Assert.Null(await Channels.CreatePostAsync(_channel.Id, _pending.Id, new ChannelPostRequest { Content = "post" }));
        Assert.Null((await Channels.GetChannelAsync(_channel.Id, _pending.Id))!.CurrentUserRole);

        Assert.True(await Channels.SubscribeAsync(_channel.Id, _pending.Id));

        Assert.True(await Messages.CanAccessConversationAsync(_pending.Id, _channel.ConversationId));
        var conversation = await Conversations.GetConversationByIdAsync(_channel.ConversationId, _pending.Id);
        Assert.Null(conversation!.CurrentUserRole);
    }

    // ---- group data and actions ----------------------------------------------------

    [Fact]
    public async Task PendingMember_CannotReadTheGroupOrItsPins()
    {
        _db.PinnedMessages.Add(new PinnedMessage { GroupId = _group.Id, MessageId = "m1", PinnedById = _owner.Id });
        await _db.SaveChangesAsync();

        Assert.Null(await Groups.GetGroupAsync(_group.Id, _pending.Id));
        Assert.Empty(await Groups.GetPinnedMessagesAsync(_group.Id, _pending.Id));
        Assert.False(await Groups.SetNotificationLevelAsync(_group.Id, _pending.Id, "None"));

        Assert.NotNull(await Groups.GetGroupAsync(_group.Id, _member.Id));
        Assert.Single(await Groups.GetPinnedMessagesAsync(_group.Id, _member.Id));
    }

    [Fact]
    public async Task PendingMember_DoesNotCountAsAMember()
    {
        var token = AddInvite();

        Assert.Equal(2, (await Groups.GetInvitePreviewAsync(token, null))!.MemberCount);
        var conversation = await Conversations.GetConversationByIdAsync(_group.ConversationId, _member.Id);
        Assert.Equal(2, conversation!.MemberCount);
        Assert.Equal("Member", conversation.CurrentUserRole);
    }

    [Fact]
    public async Task PendingMember_CannotBePromotedOrMadeOwner()
    {
        Assert.False(await Groups.UpdateMemberRoleAsync(
            _group.Id, _owner.Id, _pending.Id, new UpdateGroupMemberRoleRequest { Role = "Admin" }));
        Assert.False(await Groups.TransferOwnershipAsync(
            _group.Id, _owner.Id, new TransferGroupOwnershipRequest { NewOwnerId = _pending.Id }));

        Assert.Equal("Member", Membership(_pending).Role);
        Assert.Equal(_owner.Id, _group.OwnerId);
    }

    [Fact]
    public async Task PendingMember_CannotUseAdministratorActions()
    {
        MakePendingAnAdmin();
        var banned = AddUser(_db, "Ben");
        AddMember(_db, _group, banned, isBanned: true);
        _db.PinnedMessages.Add(new PinnedMessage { GroupId = _group.Id, MessageId = "m1", PinnedById = _owner.Id });
        await _db.SaveChangesAsync();
        var groups = Groups;

        Assert.Null(await groups.UpdateGroupAsync(_group.Id, _pending.Id, new UpdateGroupRequest { Name = "Mine" }));
        Assert.False(await groups.AddMembersAsync(_group.Id, _pending.Id, new AddGroupMembersRequest { UserIds = [Guid.NewGuid()] }));
        Assert.Null(await groups.CreateInviteLinkAsync(_group.Id, _pending.Id, new CreateGroupInviteLinkRequest()));
        Assert.False(await groups.RemoveMemberAsync(_group.Id, _pending.Id, _member.Id));
        Assert.False(await groups.MuteMemberAsync(_group.Id, _pending.Id, _member.Id, new MuteGroupMemberRequest()));
        Assert.False(await groups.BanMemberAsync(_group.Id, _pending.Id, _member.Id, new MuteGroupMemberRequest()));
        Assert.False(await groups.UnbanMemberAsync(_group.Id, _pending.Id, banned.Id));
        Assert.Empty(await groups.GetBannedMembersAsync(_group.Id, _pending.Id));
        Assert.Empty(await groups.GetPendingMembersAsync(_group.Id, _pending.Id));
        Assert.Null(await groups.PinMessageAsync(_group.Id, _pending.Id, new PinMessageRequest { MessageId = "m2" }));
        Assert.False(await groups.UnpinMessageAsync(_group.Id, _pending.Id, "m1"));
    }

    // ---- realtime -----------------------------------------------------------------

    private ChatHub Hub(User user, RecordingHubClients clients) => new(
        Messages, Conversations, Mock.Of<IUserService>(), Groups, _db, _registry,
        new MessageDeliveryService(Messages, Conversations, _registry, NullLogger<MessageDeliveryService>.Instance), NullLogger<ChatHub>.Instance)
    {
        Context = new FakeHubCallerContext("connection", user.Id),
        Clients = clients,
        Groups = _signalRGroups,
    };

    private bool InSignalRGroup => _signalRGroups.Contains($"conversation:{_group.ConversationId}", "connection");

    [Fact]
    public async Task JoinGroup_IsRefusedUntilTheMemberIsApproved()
    {
        var refused = new RecordingHubClients("connection");
        await Hub(_pending, refused).JoinGroup(_group.Id);
        Assert.Equal("MessageError", Assert.Single(refused.Sends).Method);
        Assert.False(InSignalRGroup);

        Assert.True(await Groups.ApprovePendingMemberAsync(_group.Id, _owner.Id, _pending.Id));

        var joined = new RecordingHubClients("connection");
        await Hub(_pending, joined).JoinGroup(_group.Id);
        Assert.Equal("JoinedGroup", Assert.Single(joined.Sends).Method);
        Assert.True(InSignalRGroup);
    }

    // Removed and back as a pending member between the first check and the join.
    [Fact]
    public async Task JoinGroup_RechecksTheApprovalAfterJoining()
    {
        _signalRGroups.BeforeNextAdd = () =>
        {
            Membership(_member).IsApproved = false;
            return _db.SaveChangesAsync();
        };

        await Hub(_member, new RecordingHubClients("connection")).JoinGroup(_group.Id);

        Assert.False(InSignalRGroup);
    }

    // ---- join, approve, reject, leave, ban ------------------------------------------

    [Fact]
    public async Task JoinByInvite_WithApproval_SucceedsWithoutExposingTheGroup()
    {
        var token = AddInvite();
        var newcomer = AddUser(_db, "Nia");

        foreach (var attempt in new[] { "first", "repeated" })
        {
            var joined = await Groups.JoinByInviteAsync(token, newcomer.Id);

            Assert.True(joined != null, attempt);
            Assert.True(joined.IsPendingApproval);
            Assert.Equal((_group.Id, _group.ConversationId, "Team"), (joined.Id, joined.ConversationId, joined.Name));
            Assert.Equal(2, joined.MemberCount);
            Assert.Equal("Member", joined.CurrentUserRole);
            Assert.Empty(joined.Members);
        }

        Assert.False(Membership(newcomer).IsApproved);
        Assert.False(HasConversationRow(newcomer));
        Assert.Equal(1, _db.GroupInviteLinks.Single(l => l.Token == token).UsedCount);
        Assert.Contains(await Groups.GetPendingMembersAsync(_group.Id, _owner.Id), m => m.UserId == newcomer.Id);
    }

    [Fact]
    public async Task JoinByInvite_WithoutApproval_ReturnsTheGroupAsBefore()
    {
        var token = AddInvite(requireApproval: false);
        var newcomer = AddUser(_db, "Nia");

        var joined = await Groups.JoinByInviteAsync(token, newcomer.Id);

        Assert.False(joined!.IsPendingApproval);
        Assert.Contains(joined.Members, m => m.UserId == newcomer.Id);
        Assert.True(await Messages.CanAccessConversationAsync(newcomer.Id, _group.ConversationId));
    }

    [Fact]
    public async Task ApprovedMember_GainsAccess()
    {
        Assert.True(await Groups.ApprovePendingMemberAsync(_group.Id, _owner.Id, _pending.Id));

        Assert.True(await Messages.CanAccessConversationAsync(_pending.Id, _group.ConversationId));
        Assert.True(await Messages.CanSendMessageAsync(_pending.Id, _group.ConversationId));
        var group = await Groups.GetGroupAsync(_group.Id, _pending.Id);
        Assert.False(group!.IsPendingApproval);
        Assert.Equal(3, group.MemberCount);
        Assert.True(HasConversationRow(_pending));
    }

    [Fact]
    public async Task PendingMember_CanWithdrawTheRequestOrBeRejected()
    {
        Assert.True(await Groups.RemoveMemberAsync(_group.Id, _pending.Id, _pending.Id));
        Assert.False(_db.UserGroups.Any(ug => ug.GroupId == _group.Id && ug.UserId == _pending.Id));
        Assert.Equal(0, _store.Count); // no "left the group": they never joined

        var second = AddUser(_db, "Sue");
        AddMember(_db, _group, second, isApproved: false);
        Assert.True(await Groups.RejectPendingMemberAsync(_group.Id, _owner.Id, second.Id));
        Assert.False(_db.UserGroups.Any(ug => ug.GroupId == _group.Id && ug.UserId == second.Id));
    }

    // A conversation row gives access to the conversation list, realtime and search.
    [Fact]
    public async Task UnbanningAPendingMember_ReturnsThemToPendingWithoutAccess()
    {
        Assert.True(await Groups.BanMemberAsync(_group.Id, _owner.Id, _pending.Id, new MuteGroupMemberRequest()));
        Assert.True(await Groups.UnbanMemberAsync(_group.Id, _owner.Id, _pending.Id));

        Assert.False(HasConversationRow(_pending));
        Assert.Contains(await Groups.GetPendingMembersAsync(_group.Id, _owner.Id), m => m.UserId == _pending.Id);
    }

    // Approving would add the conversation row while the ban still stands.
    [Fact]
    public async Task ApprovingABannedPendingMember_IsRefusedUntilTheyAreUnbanned()
    {
        Assert.True(await Groups.BanMemberAsync(_group.Id, _owner.Id, _pending.Id, new MuteGroupMemberRequest()));

        Assert.False(await Groups.ApprovePendingMemberAsync(_group.Id, _owner.Id, _pending.Id));
        Assert.False(HasConversationRow(_pending));

        Assert.True(await Groups.UnbanMemberAsync(_group.Id, _owner.Id, _pending.Id));
        Assert.True(await Groups.ApprovePendingMemberAsync(_group.Id, _owner.Id, _pending.Id));
        Assert.True(HasConversationRow(_pending));
    }
}
