using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using Xunit;

namespace MessagingApp.Tests;

public class GroupPermissionsTests
{
    [Theory]
    [InlineData("Owner", true)]
    [InlineData("Admin", true)]
    [InlineData("admin", true)]   // case-insensitive
    [InlineData("Member", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsElevated_MatchesOwnerAndAdmin(string? role, bool expected)
        => Assert.Equal(expected, GroupPermissions.IsElevated(role));

    [Theory]
    [InlineData("Owner", "Owner", true)]    // owner can remove anyone
    [InlineData("Owner", "Admin", true)]
    [InlineData("Owner", "Member", true)]
    [InlineData("Admin", "Member", true)]   // admin can remove members
    [InlineData("Admin", "Admin", false)]   // ...but not peers
    [InlineData("Admin", "Owner", false)]
    [InlineData("Member", "Member", false)] // members cannot remove
    public void CanRemoveMember_FollowsRoleHierarchy(string actor, string target, bool expected)
        => Assert.Equal(expected, GroupPermissions.CanRemoveMember(actor, target));

    private static Group GroupWith(Guid userId, string role, string? whoCanEdit = null, string? whoCanAdd = null, bool banned = false)
        => new()
        {
            Settings = new GroupSettings { WhoCanEditInfo = whoCanEdit ?? "Admins", WhoCanAddMember = whoCanAdd ?? "Admins" },
            UserGroups = new List<UserGroup>
            {
                new() { UserId = userId, Role = role, IsBanned = banned }
            }
        };

    [Fact]
    public void CanManageGroupInfo_TrueForAdmin()
    {
        var user = Guid.NewGuid();
        Assert.True(GroupPermissions.CanManageGroupInfo(GroupWith(user, "Admin"), user));
    }

    [Fact]
    public void CanManageGroupInfo_FalseForMember_UnlessAllMembersAllowed()
    {
        var user = Guid.NewGuid();
        Assert.False(GroupPermissions.CanManageGroupInfo(GroupWith(user, "Member"), user));
        Assert.True(GroupPermissions.CanManageGroupInfo(GroupWith(user, "Member", whoCanEdit: "AllMembers"), user));
    }

    [Fact]
    public void CanManageGroupInfo_FalseForNonMemberOrBanned()
    {
        var user = Guid.NewGuid();
        Assert.False(GroupPermissions.CanManageGroupInfo(GroupWith(Guid.NewGuid(), "Admin"), user));
        Assert.False(GroupPermissions.CanManageGroupInfo(GroupWith(user, "Admin", banned: true), user));
    }

    [Fact]
    public void CanAddMembers_RespectsSetting()
    {
        var user = Guid.NewGuid();
        Assert.False(GroupPermissions.CanAddMembers(GroupWith(user, "Member"), user));
        Assert.True(GroupPermissions.CanAddMembers(GroupWith(user, "Member", whoCanAdd: "AllMembers"), user));
        Assert.True(GroupPermissions.CanAddMembers(GroupWith(user, "Admin"), user));
    }
}
