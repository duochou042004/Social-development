using MessagingApp.Api.DTOs;

namespace MessagingApp.Api.Services;

public interface IGroupService
{
    Task<GroupDto?> CreateGroupAsync(Guid currentUserId, CreateGroupRequest request);
    Task<GroupDto?> GetGroupAsync(Guid groupId, Guid currentUserId);
    Task<GroupDto?> UpdateGroupAsync(Guid groupId, Guid currentUserId, UpdateGroupRequest request);
    Task<bool> DeleteGroupAsync(Guid groupId, Guid currentUserId);
    Task<List<GroupMemberDto>> GetMembersAsync(Guid groupId, Guid currentUserId, int skip = 0, int limit = 50);
    Task<bool> AddMembersAsync(Guid groupId, Guid currentUserId, AddGroupMembersRequest request);
    Task<bool> RemoveMemberAsync(Guid groupId, Guid currentUserId, Guid userId);
    Task<bool> UpdateMemberRoleAsync(Guid groupId, Guid currentUserId, Guid userId, UpdateGroupMemberRoleRequest request);
}
