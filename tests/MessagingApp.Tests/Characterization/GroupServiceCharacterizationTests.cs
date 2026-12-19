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
// skipped tests whose Skip text names the finding. Exception: the two F-05 tests
// cannot pass by removing the Skip alone (see the comment above ConnectMemberAsync).
public class GroupServiceCharacterizationTests
{
    private readonly MessagingDbContext _db = CreateContext();
    private readonly Mock<IMessageService> _messages = new();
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

    private GroupService Service => new(_db, _messages.Object, NullLogger<GroupService>.Instance);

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

    // ---- known defects (skipped; remove Skip when the finding is fixed) ----------

    // F-05 tests document the defect but do not yet tell it apart from a fix:
    // GroupService has no SignalR dependency today, so the recording group manager
    // they assert on is reachable only through the ChatHub instance below and they
    // fail whatever GroupService does. T3.3 must rewire them to the seam it
    // introduces (for example an injected IHubContext<ChatHub> or group manager
    // passed to GroupService) before removing the Skip.
    private async Task<(RecordingGroupManager Groups, string Connection)> ConnectMemberAsync()
    {
        var groups = new RecordingGroupManager();
        var messages = new Mock<IMessageService>();
        messages
            .Setup(m => m.GetPendingMessagesForUserAsync(It.IsAny<Guid>()))
            .ReturnsAsync(new List<MessageDto>());
        var hub = new ChatHub(
            messages.Object,
            Mock.Of<IConversationService>(),
            Mock.Of<IUserService>(),
            Mock.Of<IGroupService>(),
            _db,
            new ConnectionRegistry(),
            NullLogger<ChatHub>.Instance)
        {
            Context = new FakeHubCallerContext("conn-mia", _member.Id),
            Clients = new RecordingHubClients("conn-mia"),
            Groups = groups,
        };

        await hub.OnConnectedAsync();
        Assert.True(groups.Contains($"conversation:{_group.ConversationId}", "conn-mia"));
        return (groups, "conn-mia");
    }

    [Fact(Skip = "F-05: removal does not take the member's open connections out of the SignalR group (T3.3); rewire to the T3.3 SignalR seam before un-skipping")]
    public async Task RemoveMember_TakesTheMembersOpenConnectionOutOfTheConversationGroup()
    {
        var (groups, connection) = await ConnectMemberAsync();

        Assert.True(await Service.RemoveMemberAsync(_group.Id, _owner.Id, _member.Id));

        Assert.False(groups.Contains($"conversation:{_group.ConversationId}", connection));
    }

    [Fact(Skip = "F-05: ban does not take the member's open connections out of the SignalR group (T3.3); rewire to the T3.3 SignalR seam before un-skipping")]
    public async Task BanMember_TakesTheMembersOpenConnectionOutOfTheConversationGroup()
    {
        var (groups, connection) = await ConnectMemberAsync();

        Assert.True(await Service.BanMemberAsync(_group.Id, _owner.Id, _member.Id, new MuteGroupMemberRequest()));

        Assert.False(groups.Contains($"conversation:{_group.ConversationId}", connection));
    }
}
