using MessagingApp.Api.DTOs;

namespace MessagingApp.Api.Services;

public interface IGroupService
{
    Task<GroupDto?> CreateGroupAsync(Guid currentUserId, CreateGroupRequest request);
    Task<GroupDto?> GetGroupAsync(Guid groupId, Guid currentUserId);
    Task<GroupDto?> UpdateGroupAsync(Guid groupId, Guid currentUserId, UpdateGroupRequest request);
    // Returns the users who lost access, or null when the caller may not delete the group.
    Task<IReadOnlyCollection<Guid>?> DeleteGroupAsync(Guid groupId, Guid currentUserId);
    Task<List<GroupMemberDto>> GetMembersAsync(Guid groupId, Guid currentUserId, int skip = 0, int limit = 50);
    Task<bool> AddMembersAsync(Guid groupId, Guid currentUserId, AddGroupMembersRequest request);
    Task<bool> RemoveMemberAsync(Guid groupId, Guid currentUserId, Guid userId);
    Task<bool> UpdateMemberRoleAsync(Guid groupId, Guid currentUserId, Guid userId, UpdateGroupMemberRoleRequest request);
    Task<bool> TransferOwnershipAsync(Guid groupId, Guid currentUserId, TransferGroupOwnershipRequest request);
    Task<GroupSettingsDto?> UpdateSettingsAsync(Guid groupId, Guid currentUserId, UpdateGroupSettingsRequest request);
    Task<bool> MuteMemberAsync(Guid groupId, Guid currentUserId, Guid userId, MuteGroupMemberRequest request);
    Task<bool> BanMemberAsync(Guid groupId, Guid currentUserId, Guid userId, MuteGroupMemberRequest request);
    Task<bool> UnbanMemberAsync(Guid groupId, Guid currentUserId, Guid userId);
    Task<List<GroupMemberDto>> GetBannedMembersAsync(Guid groupId, Guid currentUserId);
    Task<GroupInviteLinkDto?> CreateInviteLinkAsync(Guid groupId, Guid currentUserId, CreateGroupInviteLinkRequest request);
    Task<InvitePreviewDto?> GetInvitePreviewAsync(string token, Guid? currentUserId);
    Task<GroupDto?> JoinByInviteAsync(string token, Guid currentUserId);
    Task<bool> RevokeInviteLinkAsync(Guid groupId, Guid currentUserId, Guid linkId);
    Task<PinnedMessageDto?> PinMessageAsync(Guid groupId, Guid currentUserId, PinMessageRequest request);
    Task<bool> UnpinMessageAsync(Guid groupId, Guid currentUserId, string messageId);
    Task<bool> SetNotificationLevelAsync(Guid groupId, Guid currentUserId, string level);
    Task<List<PinnedMessageDto>> GetPinnedMessagesAsync(Guid groupId, Guid currentUserId);
    Task<List<GroupMemberDto>> GetPendingMembersAsync(Guid groupId, Guid currentUserId);
    Task<bool> ApprovePendingMemberAsync(Guid groupId, Guid currentUserId, Guid userId);
    Task<bool> RejectPendingMemberAsync(Guid groupId, Guid currentUserId, Guid userId);
}
