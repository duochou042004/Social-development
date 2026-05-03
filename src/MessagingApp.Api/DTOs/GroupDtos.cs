using System.ComponentModel.DataAnnotations;

namespace MessagingApp.Api.DTOs;

public class CreateGroupRequest
{
    [Required]
    [StringLength(120, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; set; }

    [StringLength(500)]
    public string? AvatarUrl { get; set; }

    public List<Guid> MemberIds { get; set; } = new();
}

public class UpdateGroupRequest
{
    [StringLength(120, MinimumLength = 2)]
    public string? Name { get; set; }

    [StringLength(1000)]
    public string? Description { get; set; }

    [StringLength(500)]
    public string? AvatarUrl { get; set; }
}

public class AddGroupMembersRequest
{
    [Required]
    public List<Guid> UserIds { get; set; } = new();
}

public class UpdateGroupMemberRoleRequest
{
    [Required]
    [RegularExpression("Owner|Admin|Member")]
    public string Role { get; set; } = "Member";
}

public class GroupDto
{
    public Guid Id { get; set; }
    public Guid ConversationId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? AvatarUrl { get; set; }
    public Guid OwnerId { get; set; }
    public string Type { get; set; } = string.Empty;
    public bool IsPublic { get; set; }
    public DateTime CreatedAt { get; set; }
    public int MemberCount { get; set; }
    public string CurrentUserRole { get; set; } = string.Empty;
    public GroupSettingsDto? Settings { get; set; }
    public List<GroupMemberDto> Members { get; set; } = new();
}

public class GroupMemberDto
{
    public Guid UserId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }
    public string Role { get; set; } = string.Empty;
    public DateTime JoinedAt { get; set; }
    public DateTime? MutedUntil { get; set; }
    public bool IsBanned { get; set; }
}

public class GroupSettingsDto
{
    public string WhoCanSendMessage { get; set; } = string.Empty;
    public string WhoCanAddMember { get; set; } = string.Empty;
    public string WhoCanEditInfo { get; set; } = string.Empty;
    public bool RequireApprovalToJoin { get; set; }
}