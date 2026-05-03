using Microsoft.EntityFrameworkCore;
using MessagingApp.Api.Data;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Models;

namespace MessagingApp.Api.Services;

public class GroupService : IGroupService
{
    private static readonly HashSet<string> ElevatedRoles = new(StringComparer.OrdinalIgnoreCase) { "Owner", "Admin" };

    private readonly MessagingDbContext _dbContext;
    private readonly ILogger<GroupService> _logger;

    public GroupService(MessagingDbContext dbContext, ILogger<GroupService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<GroupDto?> CreateGroupAsync(Guid currentUserId, CreateGroupRequest request)
    {
        var distinctMemberIds = request.MemberIds
            .Where(id => id != Guid.Empty && id != currentUserId)
            .Distinct()
            .ToList();

        var existingUsers = await _dbContext.Users
            .Where(u => distinctMemberIds.Contains(u.Id))
            .Select(u => u.Id)
            .ToListAsync();

        var participantIds = new[] { currentUserId }.Concat(existingUsers).Distinct().ToList();

        await using var transaction = await _dbContext.Database.BeginTransactionAsync();

        var conversation = new Conversation
        {
            Type = "Group",
            CreatedAt = DateTime.UtcNow
        };
        _dbContext.Conversations.Add(conversation);
        await _dbContext.SaveChangesAsync();

        var group = new Group
        {
            ConversationId = conversation.Id,
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            AvatarUrl = request.AvatarUrl,
            OwnerId = currentUserId,
            Type = "Group",
            CreatedAt = DateTime.UtcNow,
            Settings = new GroupSettings()
        };
        _dbContext.Groups.Add(group);
        await _dbContext.SaveChangesAsync();

        foreach (var participantId in participantIds)
        {
            _dbContext.UserConversations.Add(new UserConversation
            {
                UserId = participantId,
                ConversationId = conversation.Id,
                JoinedAt = DateTime.UtcNow
            });

            _dbContext.UserGroups.Add(new UserGroup
            {
                UserId = participantId,
                GroupId = group.Id,
                Role = participantId == currentUserId ? "Owner" : "Member",
                JoinedAt = DateTime.UtcNow
            });
        }

        await _dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        _logger.LogInformation("Group {GroupId} created by user {UserId} with {MemberCount} members", group.Id, currentUserId, participantIds.Count);

        return await GetGroupAsync(group.Id, currentUserId);
    }

    public async Task<GroupDto?> GetGroupAsync(Guid groupId, Guid currentUserId)
    {
        var group = await BuildGroupQuery()
            .FirstOrDefaultAsync(g => g.Id == groupId && !g.IsDeleted);

        if (group == null || !IsActiveMember(group, currentUserId))
        {
            return null;
        }

        return MapToDto(group, currentUserId);
    }

    public async Task<GroupDto?> UpdateGroupAsync(Guid groupId, Guid currentUserId, UpdateGroupRequest request)
    {
        var group = await _dbContext.Groups
            .Include(g => g.UserGroups)
            .FirstOrDefaultAsync(g => g.Id == groupId && !g.IsDeleted);

        if (group == null || !CanManageGroupInfo(group, currentUserId))
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(request.Name))
        {
            group.Name = request.Name.Trim();
        }

        if (request.Description != null)
        {
            group.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        }

        if (request.AvatarUrl != null)
        {
            group.AvatarUrl = string.IsNullOrWhiteSpace(request.AvatarUrl) ? null : request.AvatarUrl;
        }

        group.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();

        return await GetGroupAsync(groupId, currentUserId);
    }

    public async Task<bool> DeleteGroupAsync(Guid groupId, Guid currentUserId)
    {
        var group = await _dbContext.Groups
            .Include(g => g.UserGroups)
            .FirstOrDefaultAsync(g => g.Id == groupId && !g.IsDeleted);

        if (group == null || group.OwnerId != currentUserId)
        {
            return false;
        }

        group.IsDeleted = true;
        group.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Group {GroupId} soft deleted by owner {UserId}", groupId, currentUserId);
        return true;
    }

    public async Task<List<GroupMemberDto>> GetMembersAsync(Guid groupId, Guid currentUserId, int skip = 0, int limit = 50)
    {
        var canAccess = await _dbContext.UserGroups
            .AnyAsync(ug => ug.GroupId == groupId && ug.UserId == currentUserId && !ug.IsBanned);

        if (!canAccess)
        {
            return new List<GroupMemberDto>();
        }

        var safeLimit = Math.Clamp(limit, 1, 100);
        return await _dbContext.UserGroups
            .Include(ug => ug.User)
            .Where(ug => ug.GroupId == groupId && !ug.IsBanned)
            .OrderBy(ug => ug.Role == "Owner" ? 0 : ug.Role == "Admin" ? 1 : 2)
            .ThenBy(ug => ug.User.DisplayName)
            .Skip(Math.Max(0, skip))
            .Take(safeLimit)
            .Select(ug => new GroupMemberDto
            {
                UserId = ug.UserId,
                DisplayName = ug.User.DisplayName,
                AvatarUrl = ug.User.AvatarUrl,
                Role = ug.Role,
                JoinedAt = ug.JoinedAt,
                MutedUntil = ug.MutedUntil,
                IsBanned = ug.IsBanned
            })
            .ToListAsync();
    }

    public async Task<bool> AddMembersAsync(Guid groupId, Guid currentUserId, AddGroupMembersRequest request)
    {
        var group = await _dbContext.Groups
            .Include(g => g.UserGroups)
            .FirstOrDefaultAsync(g => g.Id == groupId && !g.IsDeleted);

        if (group == null || !CanAddMembers(group, currentUserId))
        {
            return false;
        }

        var userIds = request.UserIds.Where(id => id != Guid.Empty).Distinct().ToList();
        var existingUserIds = await _dbContext.Users
            .Where(u => userIds.Contains(u.Id))
            .Select(u => u.Id)
            .ToListAsync();

        var existingMemberIds = await _dbContext.UserGroups
            .Where(ug => ug.GroupId == groupId)
            .Select(ug => ug.UserId)
            .ToListAsync();

        var newMemberIds = existingUserIds.Except(existingMemberIds).ToList();
        if (newMemberIds.Count == 0)
        {
            return true;
        }

        foreach (var userId in newMemberIds)
        {
            _dbContext.UserGroups.Add(new UserGroup
            {
                GroupId = group.Id,
                UserId = userId,
                Role = "Member",
                JoinedAt = DateTime.UtcNow
            });

            _dbContext.UserConversations.Add(new UserConversation
            {
                ConversationId = group.ConversationId,
                UserId = userId,
                JoinedAt = DateTime.UtcNow
            });
        }

        await _dbContext.SaveChangesAsync();
        return true;
    }

    public async Task<bool> RemoveMemberAsync(Guid groupId, Guid currentUserId, Guid userId)
    {
        var group = await _dbContext.Groups
            .Include(g => g.UserGroups)
            .FirstOrDefaultAsync(g => g.Id == groupId && !g.IsDeleted);

        if (group == null)
        {
            return false;
        }

        var currentMember = group.UserGroups.FirstOrDefault(ug => ug.UserId == currentUserId && !ug.IsBanned);
        var targetMember = group.UserGroups.FirstOrDefault(ug => ug.UserId == userId);

        if (currentMember == null || targetMember == null)
        {
            return false;
        }

        var isSelfLeave = currentUserId == userId;
        if (targetMember.Role == "Owner")
        {
            return false;
        }

        if (!isSelfLeave && !CanRemoveMember(currentMember.Role, targetMember.Role))
        {
            return false;
        }

        _dbContext.UserGroups.Remove(targetMember);

        var userConversation = await _dbContext.UserConversations
            .FirstOrDefaultAsync(uc => uc.UserId == userId && uc.ConversationId == group.ConversationId);
        if (userConversation != null)
        {
            _dbContext.UserConversations.Remove(userConversation);
        }

        await _dbContext.SaveChangesAsync();
        return true;
    }

    public async Task<bool> UpdateMemberRoleAsync(Guid groupId, Guid currentUserId, Guid userId, UpdateGroupMemberRoleRequest request)
    {
        if (request.Role == "Owner")
        {
            return false;
        }

        var group = await _dbContext.Groups
            .Include(g => g.UserGroups)
            .FirstOrDefaultAsync(g => g.Id == groupId && !g.IsDeleted);

        if (group == null || group.OwnerId != currentUserId || userId == currentUserId)
        {
            return false;
        }

        var targetMember = group.UserGroups.FirstOrDefault(ug => ug.UserId == userId && !ug.IsBanned);
        if (targetMember == null || targetMember.Role == "Owner")
        {
            return false;
        }

        targetMember.Role = request.Role;
        await _dbContext.SaveChangesAsync();
        return true;
    }

    private IQueryable<Group> BuildGroupQuery()
    {
        return _dbContext.Groups
            .Include(g => g.Settings)
            .Include(g => g.UserGroups)
            .ThenInclude(ug => ug.User);
    }

    private static bool IsActiveMember(Group group, Guid userId)
    {
        return group.UserGroups.Any(ug => ug.UserId == userId && !ug.IsBanned);
    }

    private static bool CanManageGroupInfo(Group group, Guid userId)
    {
        var member = group.UserGroups.FirstOrDefault(ug => ug.UserId == userId && !ug.IsBanned);
        if (member == null) return false;

        return group.Settings?.WhoCanEditInfo == "AllMembers" || ElevatedRoles.Contains(member.Role);
    }

    private static bool CanAddMembers(Group group, Guid userId)
    {
        var member = group.UserGroups.FirstOrDefault(ug => ug.UserId == userId && !ug.IsBanned);
        if (member == null) return false;

        return group.Settings?.WhoCanAddMember == "AllMembers" || ElevatedRoles.Contains(member.Role);
    }

    private static bool CanRemoveMember(string currentRole, string targetRole)
    {
        if (currentRole == "Owner") return true;
        return currentRole == "Admin" && targetRole == "Member";
    }

    private static GroupDto MapToDto(Group group, Guid currentUserId)
    {
        var currentMember = group.UserGroups.First(ug => ug.UserId == currentUserId);
        var activeMembers = group.UserGroups.Where(ug => !ug.IsBanned).ToList();

        return new GroupDto
        {
            Id = group.Id,
            ConversationId = group.ConversationId,
            Name = group.Name,
            Description = group.Description,
            AvatarUrl = group.AvatarUrl,
            OwnerId = group.OwnerId,
            Type = group.Type,
            IsPublic = group.IsPublic,
            CreatedAt = group.CreatedAt,
            MemberCount = activeMembers.Count,
            CurrentUserRole = currentMember.Role,
            Settings = group.Settings == null ? null : new GroupSettingsDto
            {
                WhoCanSendMessage = group.Settings.WhoCanSendMessage,
                WhoCanAddMember = group.Settings.WhoCanAddMember,
                WhoCanEditInfo = group.Settings.WhoCanEditInfo,
                RequireApprovalToJoin = group.Settings.RequireApprovalToJoin
            },
            Members = activeMembers
                .OrderBy(ug => ug.Role == "Owner" ? 0 : ug.Role == "Admin" ? 1 : 2)
                .ThenBy(ug => ug.User.DisplayName)
                .Take(20)
                .Select(ug => new GroupMemberDto
                {
                    UserId = ug.UserId,
                    DisplayName = ug.User.DisplayName,
                    AvatarUrl = ug.User.AvatarUrl,
                    Role = ug.Role,
                    JoinedAt = ug.JoinedAt,
                    MutedUntil = ug.MutedUntil,
                    IsBanned = ug.IsBanned
                })
                .ToList()
        };
    }
}
