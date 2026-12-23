using MessagingApp.Api.Data;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Hubs;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;
using static MessagingApp.Tests.Characterization.CharacterizationData;

namespace MessagingApp.Tests.Characterization;

// Characterization tests for GroupService remove and ban (T1.3, F-21). EF InMemory
// plus a mocked IMessageService that records system messages. Known defects are
// skipped tests whose Skip text names the finding.
public class GroupServiceCharacterizationTests
{
    private readonly MessagingDbContext _db = CreateContext();
    private readonly Mock<IMessageService> _messages = new();
    private readonly ConnectionRegistry _registry = new();
    private readonly RecordingGroupManager _signalRGroups = new();
    private readonly List<(Guid Actor, SystemMessage Request)> _systemMessages = new();
    private readonly User _owner;
    private readonly User _admin;
    private readonly User _member;
    private readonly User _other;
    private readonly Group _group;

    public GroupServiceCharacterizationTests()
    {
        _messages
            .Setup(m => m.CreateSystemMessageAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>()))
            .Callback((Guid actor, Guid conversationId, string type, string content) => _systemMessages.Add((actor, new(conversationId, type, content))))
            .ReturnsAsync(new MessageDto());

        _owner = AddUser(_db, "Olivia");
        _admin = AddUser(_db, "Adam");
        _member = AddUser(_db, "Mia");
        _other = AddUser(_db, "Max");
        _group = AddGroup(_db, _owner, name: "Team");
        AddMember(_db, _group, _admin, role: "Admin");
        AddMember(_db, _group, _member);
        AddMember(_db, _group, _other);
    }

    private sealed record SystemMessage(Guid ConversationId, string SystemMessageType, string Content);

    private ConversationGroupEvictor Evictor
        => new(new RecordingHubContext(_signalRGroups), _registry, NullLogger<ConversationGroupEvictor>.Instance);

    private GroupService Service => new(_db, _messages.Object, Evictor, NullLogger<GroupService>.Instance);

    private Task<UserGroup?> MembershipAsync(User user)
        => _db.UserGroups.AsNoTracking().FirstOrDefaultAsync(ug => ug.GroupId == _group.Id && ug.UserId == user.Id);

    private Task<bool> HasConversationRowAsync(User user)
        => _db.UserConversations.AnyAsync(uc => uc.ConversationId == _group.ConversationId && uc.UserId == user.Id);

    // ---- remove -------------------------------------------------------------------

    [Fact]
    public async Task RemoveMember_ByAdmin_DeletesMembershipAndConversationRowThenPostsASystemMessage()
    {
        Assert.True(await Service.RemoveMemberAsync(_group.Id, _admin.Id, _member.Id));

        Assert.Null(await MembershipAsync(_member));
        Assert.False(await HasConversationRowAsync(_member));
        var (actor, request) = Assert.Single(_systemMessages);
        Assert.Equal(_admin.Id, actor);
        Assert.Equal(_group.ConversationId, request.ConversationId);
        Assert.Equal("remove_member", request.SystemMessageType);
        Assert.Equal("Adam removed Mia from the group", request.Content);
    }

    [Fact]
    public async Task RemoveMember_SelfLeave_PostsTheLeaveMessageWhileStillAMember()
    {
        var stillMemberWhenPosted = false;
        _messages
            .Setup(m => m.CreateSystemMessageAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>()))
            .Callback((Guid actor, Guid conversationId, string type, string content) =>
            {
                _systemMessages.Add((actor, new(conversationId, type, content)));
                stillMemberWhenPosted = _db.UserGroups.AsNoTracking()
                    .Any(ug => ug.GroupId == _group.Id && ug.UserId == _member.Id);
            })
            .ReturnsAsync(new MessageDto());

        Assert.True(await Service.RemoveMemberAsync(_group.Id, _member.Id, _member.Id));

        Assert.True(stillMemberWhenPosted);
        var (_, request) = Assert.Single(_systemMessages);
        Assert.Equal(("leave", "Mia left the group"), (request.SystemMessageType, request.Content));
        Assert.Null(await MembershipAsync(_member));
        Assert.False(await HasConversationRowAsync(_member));
    }

    [Fact]
    public async Task RemoveMember_FollowsTheRoleRulesAndNeverRemovesTheOwner()
    {
        var service = Service;

        Assert.False(await service.RemoveMemberAsync(_group.Id, _owner.Id, _owner.Id));
        Assert.False(await service.RemoveMemberAsync(_group.Id, _admin.Id, _owner.Id));
        Assert.False(await service.RemoveMemberAsync(_group.Id, _member.Id, _other.Id));
        Assert.False(await service.RemoveMemberAsync(_group.Id, _member.Id, _admin.Id));
        Assert.False(await service.RemoveMemberAsync(_group.Id, Guid.NewGuid(), _member.Id));
        Assert.False(await service.RemoveMemberAsync(_group.Id, _admin.Id, Guid.NewGuid()));
        Assert.False(await service.RemoveMemberAsync(Guid.NewGuid(), _owner.Id, _member.Id));
        Assert.Empty(_systemMessages);
        Assert.Equal(4, await _db.UserGroups.CountAsync(ug => ug.GroupId == _group.Id));

        var secondAdmin = AddUser(_db, "Ada");
        AddMember(_db, _group, secondAdmin, role: "Admin");
        Assert.False(await service.RemoveMemberAsync(_group.Id, _admin.Id, secondAdmin.Id));
        Assert.True(await service.RemoveMemberAsync(_group.Id, _owner.Id, secondAdmin.Id));
    }

    [Fact]
    public async Task RemoveMember_ByABannedAdmin_IsRefused()
    {
        var bannedAdmin = AddUser(_db, "Banned Admin");
        AddMember(_db, _group, bannedAdmin, role: "Admin", isBanned: true);

        Assert.False(await Service.RemoveMemberAsync(_group.Id, bannedAdmin.Id, _member.Id));
        Assert.NotNull(await MembershipAsync(_member));
    }

    [Fact]
    public async Task RemoveMember_WhenTheSystemMessageFails_StillSucceeds()
    {
        _messages
            .Setup(m => m.CreateSystemMessageAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>()))
            .ThrowsAsync(new InvalidOperationException("mongo down"));

        Assert.True(await Service.RemoveMemberAsync(_group.Id, _owner.Id, _member.Id));
        Assert.Null(await MembershipAsync(_member));
    }

    // ---- ban ----------------------------------------------------------------------

    [Fact]
    public async Task BanMember_KeepsTheMembershipAsBannedAndMutedRemovesTheConversationRowAndPostsASystemMessage()
    {
        Assert.True(await Service.BanMemberAsync(_group.Id, _admin.Id, _member.Id, new MuteGroupMemberRequest()));

        var membership = await MembershipAsync(_member);
        Assert.NotNull(membership);
        Assert.True(membership.IsBanned);
        Assert.Equal(DateTime.MaxValue, membership.MutedUntil);
        Assert.False(await HasConversationRowAsync(_member));
        var (actor, request) = Assert.Single(_systemMessages);
        Assert.Equal(_admin.Id, actor);
        Assert.Equal(("ban", "Adam banned Mia"), (request.SystemMessageType, request.Content));

        Assert.Null(await Service.GetGroupAsync(_group.Id, _member.Id));
        Assert.Contains(await Service.GetBannedMembersAsync(_group.Id, _admin.Id), m => m.UserId == _member.Id);
    }

    [Fact]
    public async Task BanMember_FollowsTheRoleRulesAndNeverBansTheOwner()
    {
        var service = Service;
        var request = new MuteGroupMemberRequest();

        Assert.False(await service.BanMemberAsync(_group.Id, _admin.Id, _owner.Id, request));
        Assert.False(await service.BanMemberAsync(_group.Id, _member.Id, _other.Id, request));
        Assert.False(await service.BanMemberAsync(_group.Id, _member.Id, _admin.Id, request));
        Assert.False(await service.BanMemberAsync(_group.Id, Guid.NewGuid(), _member.Id, request));
        Assert.Empty(_systemMessages);
        Assert.All(await _db.UserGroups.Where(ug => ug.GroupId == _group.Id).ToListAsync(), ug => Assert.False(ug.IsBanned));

        Assert.True(await service.BanMemberAsync(_group.Id, _owner.Id, _admin.Id, request));
    }

    [Fact]
    public async Task UnbanMember_ByElevatedMember_ClearsTheBanAndRestoresTheConversationRow()
    {
        await Service.BanMemberAsync(_group.Id, _owner.Id, _member.Id, new MuteGroupMemberRequest());

        Assert.False(await Service.UnbanMemberAsync(_group.Id, _other.Id, _member.Id));
        Assert.True(await Service.UnbanMemberAsync(_group.Id, _admin.Id, _member.Id));
        Assert.False(await Service.UnbanMemberAsync(_group.Id, _admin.Id, _member.Id));

        var membership = await MembershipAsync(_member);
        Assert.False(membership!.IsBanned);
        Assert.Null(membership.MutedUntil);
        Assert.True(await HasConversationRowAsync(_member));
        Assert.NotNull(await Service.GetGroupAsync(_group.Id, _member.Id));
    }

    // A ban keeps the role, so the role alone must not authorize the actor.
    [Fact]
    public async Task UnbanMember_ByABannedAdmin_IsRefusedForThemselvesAndForOthers()
    {
        var request = new MuteGroupMemberRequest();
        Assert.True(await Service.BanMemberAsync(_group.Id, _owner.Id, _member.Id, request));
        Assert.True(await Service.BanMemberAsync(_group.Id, _owner.Id, _admin.Id, request));

        Assert.False(await Service.UnbanMemberAsync(_group.Id, _admin.Id, _admin.Id));
        Assert.False(await Service.UnbanMemberAsync(_group.Id, _admin.Id, _member.Id));

        foreach (var user in new[] { _admin, _member })
        {
            var membership = await MembershipAsync(user);
            Assert.True(membership!.IsBanned);
            Assert.Equal(DateTime.MaxValue, membership.MutedUntil);
            Assert.False(await HasConversationRowAsync(user));
        }
    }

    [Fact]
    public async Task UnbanMember_ByTheOwner_GivesABannedAdminTheirRightsBack()
    {
        var request = new MuteGroupMemberRequest();
        Assert.True(await Service.BanMemberAsync(_group.Id, _owner.Id, _member.Id, request));
        Assert.True(await Service.BanMemberAsync(_group.Id, _owner.Id, _admin.Id, request));

        Assert.True(await Service.UnbanMemberAsync(_group.Id, _owner.Id, _admin.Id));

        Assert.True(await HasConversationRowAsync(_admin));
        Assert.True(await Service.UnbanMemberAsync(_group.Id, _admin.Id, _member.Id));
    }

    // ---- SignalR group membership (T3.3, F-05) -------------------------------------

    private string GroupName => $"conversation:{_group.ConversationId}";

    private ChatHub Hub(User user, string connection, IGroupService? groupService = null)
    {
        _messages
            .Setup(m => m.GetPendingMessagesForUserAsync(It.IsAny<Guid>()))
            .ReturnsAsync(new List<MessageDto>());
        return new ChatHub(
            _messages.Object,
            Mock.Of<IConversationService>(),
            Mock.Of<IUserService>(),
            groupService ?? Mock.Of<IGroupService>(),
            _db,
            _registry,
            null!,
            NullLogger<ChatHub>.Instance)
        {
            Context = new FakeHubCallerContext(connection, user.Id),
            Clients = new RecordingHubClients(connection),
            Groups = _signalRGroups,
        };
    }

    // Two connections of the member and one of another member, all in the group.
    private async Task ConnectAsync()
    {
        await Hub(_member, "mia-phone").OnConnectedAsync();
        await Hub(_member, "mia-laptop").OnConnectedAsync();
        await Hub(_other, "max").OnConnectedAsync();
        Assert.True(InGroup("mia-phone") && InGroup("mia-laptop") && InGroup("max"));
    }

    private bool InGroup(string connection) => _signalRGroups.Contains(GroupName, connection);

    private void AssertOnlyTheMemberWasEvicted()
    {
        Assert.False(InGroup("mia-phone"));
        Assert.False(InGroup("mia-laptop"));
        Assert.True(InGroup("max"));
    }

    [Fact]
    public async Task RemoveMember_TakesTheMembersOpenConnectionsOutOfTheConversationGroup()
    {
        await ConnectAsync();

        Assert.True(await Service.RemoveMemberAsync(_group.Id, _owner.Id, _member.Id));

        AssertOnlyTheMemberWasEvicted();
    }

    [Fact]
    public async Task BanMember_TakesTheMembersOpenConnectionsOutOfTheConversationGroup()
    {
        await ConnectAsync();

        Assert.True(await Service.BanMemberAsync(_group.Id, _owner.Id, _member.Id, new MuteGroupMemberRequest()));

        AssertOnlyTheMemberWasEvicted();
    }

    [Fact]
    public async Task Leave_TakesTheMembersOpenConnectionsOutOfTheConversationGroup()
    {
        await ConnectAsync();

        Assert.True(await Service.RemoveMemberAsync(_group.Id, _member.Id, _member.Id));

        AssertOnlyTheMemberWasEvicted();
    }

    [Fact]
    public async Task RefusedRemoval_KeepsTheConnectionsInTheGroup()
    {
        await ConnectAsync();

        Assert.False(await Service.RemoveMemberAsync(_group.Id, _other.Id, _member.Id));
        Assert.Null(await Service.DeleteGroupAsync(_group.Id, _admin.Id));

        Assert.True(InGroup("mia-phone") && InGroup("mia-laptop") && InGroup("max"));
    }

    [Fact]
    public async Task DeleteGroup_EvictsEveryoneAndReturnsTheUsersWhoLostAccess()
    {
        // Channel subscribers have a conversation row but no UserGroup row.
        var subscriber = AddUser(_db, "Sam");
        _db.UserConversations.Add(new UserConversation { UserId = subscriber.Id, ConversationId = _group.ConversationId });
        await _db.SaveChangesAsync();
        await ConnectAsync();
        await Hub(subscriber, "sam").OnConnectedAsync();

        var lostAccess = await Service.DeleteGroupAsync(_group.Id, _owner.Id);

        Assert.Equal(
            new[] { _owner, _admin, _member, _other, subscriber }.Select(u => u.Id).Order(),
            lostAccess!.Order());
        Assert.All(new[] { "mia-phone", "mia-laptop", "max", "sam" }, c => Assert.False(InGroup(c)));
    }

    [Fact]
    public async Task RejectPendingMember_TakesTheirConnectionOutOfTheConversationGroup()
    {
        var pending = AddUser(_db, "Pia");
        _db.UserGroups.Add(new UserGroup { GroupId = _group.Id, UserId = pending.Id, IsApproved = false });
        await _db.SaveChangesAsync();
        _registry.AddConnection(pending.Id, "pia");
        await _signalRGroups.AddToGroupAsync("pia", GroupName);

        Assert.True(await Service.RejectPendingMemberAsync(_group.Id, _owner.Id, pending.Id));

        Assert.False(InGroup("pia"));
    }

    // The removal finds the connection before it has joined, so the hub must notice.
    [Fact]
    public async Task RemovalWhileConnecting_DoesNotLeaveTheConnectionInTheGroup()
    {
        _signalRGroups.BeforeNextAdd = () => Service.RemoveMemberAsync(_group.Id, _owner.Id, _member.Id);

        await Hub(_member, "mia-phone").OnConnectedAsync();

        Assert.False(InGroup("mia-phone"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task JoinGroup_KeepsTheConnectionOnlyWhenStillAMember(bool removedWhileJoining)
    {
        var hub = Hub(_member, "mia-phone", Service);
        if (removedWhileJoining)
        {
            _signalRGroups.BeforeNextAdd = () => Service.RemoveMemberAsync(_group.Id, _owner.Id, _member.Id);
        }

        await hub.JoinGroup(_group.Id);

        Assert.Equal(!removedWhileJoining, InGroup("mia-phone"));
        Assert.Equal(
            removedWhileJoining ? "MessageError" : "JoinedGroup",
            Assert.Single(((RecordingHubClients)hub.Clients).Sends).Method);
    }
}
