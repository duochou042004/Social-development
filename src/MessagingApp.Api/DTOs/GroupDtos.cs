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

public class TransferGroupOwnershipRequest
{
    [Required]
    public Guid NewOwnerId { get; set; }
}

public class UpdateGroupSettingsRequest
{
    [RegularExpression("AllMembers|OnlyAdmins")]
    public string WhoCanSendMessage { get; set; } = "AllMembers";

    [RegularExpression("AllMembers|OnlyAdmins")]
    public string WhoCanAddMember { get; set; } = "OnlyAdmins";

    [RegularExpression("AllMembers|OnlyAdmins")]
    public string WhoCanEditInfo { get; set; } = "OnlyAdmins";

    public bool RequireApprovalToJoin { get; set; }
}

public class MuteGroupMemberRequest
{
    public DateTime? MutedUntil { get; set; }

    [StringLength(500)]
    public string? Reason { get; set; }
}

public class SetGroupNotificationLevelRequest
{
    [Required]
    [StringLength(20)]
    public string Level { get; set; } = "All"; // All | MentionOnly | None
}

public class CreateGroupInviteLinkRequest
{
    public DateTime? ExpiresAt { get; set; }

    [Range(1, 100000)]
    public int? MaxUses { get; set; }
}

public class GroupInviteLinkDto
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public string Token { get; set; } = string.Empty;
    public DateTime? ExpiresAt { get; set; }
    public int? MaxUses { get; set; }
    public int UsedCount { get; set; }
    public bool IsRevoked { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class InvitePreviewDto
{
    public Guid GroupId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? AvatarUrl { get; set; }
    public string Type { get; set; } = string.Empty;
    public int MemberCount { get; set; }
    public bool CanJoin { get; set; }
    public string? Error { get; set; }
}

public class PinMessageRequest
{
    [Required]
    public string MessageId { get; set; } = string.Empty;
}

public class PinnedMessageDto
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public string MessageId { get; set; } = string.Empty;
    public Guid PinnedById { get; set; }
    public DateTime PinnedAt { get; set; }
}

public class CreateChannelRequest
{
    [Required]
    [StringLength(120, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; set; }

    [StringLength(500)]
    public string? AvatarUrl { get; set; }

    public bool IsPublic { get; set; } = true;

    [StringLength(80)]
    public string? Category { get; set; }
}

public class ChannelDto
{
    public Guid Id { get; set; }
    public Guid ConversationId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? AvatarUrl { get; set; }
    public Guid OwnerId { get; set; }
    public bool IsPublic { get; set; }
    public string? Category { get; set; }
    public int SubscriberCount { get; set; }
    public int PostCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsSubscribed { get; set; }
    public string? CurrentUserRole { get; set; }
}

public class ChannelPostRequest
{
    [StringLength(5000)]
    public string? Content { get; set; }

    public string Type { get; set; } = "text";
    public string? MediaUrl { get; set; }
    public string? ThumbnailUrl { get; set; }
    public MessageMetadataDto? Metadata { get; set; }
    public DateTime? ScheduledAt { get; set; }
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
    public string? NotificationLevel { get; set; }
    public GroupSettingsDto? Settings { get; set; }
    public List<GroupMemberDto> Members { get; set; } = new();
    public int PendingMemberCount { get; set; }

    // True only when joining by invite needs approval (the answer and its ConversationAdded event):
    // the request is stored, but there is no access yet.
    public bool IsPendingApproval { get; set; }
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