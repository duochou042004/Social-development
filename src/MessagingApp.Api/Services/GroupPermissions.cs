using MessagingApp.Api.Models;

namespace MessagingApp.Api.Services;

// Pure group role/permission rules, extracted from GroupService so the role model
// is a single, testable responsibility. Behaviour matches the previous inline logic.
public static class GroupPermissions
{
    private static readonly HashSet<string> ElevatedRoles =
        new(StringComparer.OrdinalIgnoreCase) { "Owner", "Admin" };

    public static bool IsElevated(string? role) => role != null && ElevatedRoles.Contains(role);

    // Owner can remove anyone; Admin can remove only Members.
    public static bool CanRemoveMember(string currentRole, string targetRole)
    {
        if (currentRole == "Owner") return true;
        return currentRole == "Admin" && targetRole == "Member";
    }

    public static bool CanManageGroupInfo(Group group, Guid userId)
    {
        var member = group.UserGroups.FirstOrDefault(ug => ug.UserId == userId && !ug.IsBanned && ug.IsApproved);
        if (member == null) return false;

        return group.Settings?.WhoCanEditInfo == "AllMembers" || IsElevated(member.Role);
    }

    public static bool CanAddMembers(Group group, Guid userId)
    {
        var member = group.UserGroups.FirstOrDefault(ug => ug.UserId == userId && !ug.IsBanned && ug.IsApproved);
        if (member == null) return false;

        return group.Settings?.WhoCanAddMember == "AllMembers" || IsElevated(member.Role);
    }
}
