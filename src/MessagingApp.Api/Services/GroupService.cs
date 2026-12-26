using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using MessagingApp.Api.Data;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Models;

namespace MessagingApp.Api.Services;

public class GroupService : IGroupService
{
    private readonly MessagingDbContext _dbContext;
    private readonly IMessageService _messageService;
    private readonly ConversationGroupEvictor _evictor;
    private readonly ILogger<GroupService> _logger;

    public GroupService(MessagingDbContext dbContext, IMessageService messageService, ConversationGroupEvictor evictor, ILogger<GroupService> logger)
    {
        _dbContext = dbContext;
        _messageService = messageService;
        _evictor = evictor;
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

        var strategy = _dbContext.Database.CreateExecutionStrategy();
        var groupId = await strategy.ExecuteAsync(async () =>
        {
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
            return group.Id;
        });

        var createdGroup = await _dbContext.Groups.FirstAsync(g => g.Id == groupId);
        _logger.LogInformation("Group {GroupId} created by user {UserId} with {MemberCount} members", groupId, currentUserId, participantIds.Count);

        var creatorName = await GetUserDisplayNameAsync(currentUserId);
        await CreateSystemMessageAsync(createdGroup, currentUserId, "create", $"{creatorName} created the group");

        return await GetGroupAsync(groupId, currentUserId);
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

        if (group == null || !GroupPermissions.CanManageGroupInfo(group, currentUserId))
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

        var actorName = await GetUserDisplayNameAsync(currentUserId);
        await CreateSystemMessageAsync(group, currentUserId, "update", $"{actorName} updated group information");

        return await GetGroupAsync(groupId, currentUserId);
    }

    public async Task<IReadOnlyCollection<Guid>?> DeleteGroupAsync(Guid groupId, Guid currentUserId)
    {
        var group = await _dbContext.Groups
            .Include(g => g.UserGroups)
            .FirstOrDefaultAsync(g => g.Id == groupId && !g.IsDeleted);

        if (group == null || group.OwnerId != currentUserId)
        {
            return null;
        }

        group.IsDeleted = true;
        group.UpdatedAt = DateTime.UtcNow;
        // Channel subscribers have a conversation row but no UserGroup row.
        var userConversations = await _dbContext.UserConversations.Where(uc => uc.ConversationId == group.ConversationId).ToListAsync();
        var userIds = userConversations.Select(uc => uc.UserId)
            .Union(group.UserGroups.Where(ug => !ug.IsBanned).Select(ug => ug.UserId))
            .ToList();
        _dbContext.UserConversations.RemoveRange(userConversations);
        await _dbContext.SaveChangesAsync();
        await _evictor.EvictAsync(group.ConversationId, userIds);

        _logger.LogInformation("Group {GroupId} soft deleted by owner {UserId}", groupId, currentUserId);
        return userIds;
    }

    public async Task<List<GroupMemberDto>> GetMembersAsync(Guid groupId, Guid currentUserId, int skip = 0, int limit = 50)
    {
        var canAccess = await _dbContext.UserGroups
            .AnyAsync(ug => ug.GroupId == groupId && ug.UserId == currentUserId && !ug.IsBanned && ug.IsApproved);

        if (!canAccess)
        {
            return new List<GroupMemberDto>();
        }

        var safeLimit = Math.Clamp(limit, 1, 100);
        return await _dbContext.UserGroups
            .Include(ug => ug.User)
            .Where(ug => ug.GroupId == groupId && !ug.IsBanned && ug.IsApproved)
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

        if (group == null || !GroupPermissions.CanAddMembers(group, currentUserId))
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
        }

        await AddConversationRowsAsync(group.ConversationId, newMemberIds);
        await _dbContext.SaveChangesAsync();
        var actorName = await GetUserDisplayNameAsync(currentUserId);
        var addedNames = await GetUserDisplayNamesAsync(newMemberIds);
        await CreateSystemMessageAsync(group, currentUserId, "add_member", $"{actorName} added {string.Join(", ", addedNames)} to the group");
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

        // A pending member may only withdraw their own request.
        var isSelfLeave = currentUserId == userId;
        var currentMember = group.UserGroups.FirstOrDefault(ug => ug.UserId == currentUserId && !ug.IsBanned && (ug.IsApproved || isSelfLeave));
        var targetMember = group.UserGroups.FirstOrDefault(ug => ug.UserId == userId);

        if (currentMember == null || targetMember == null)
        {
            return false;
        }

        if (targetMember.Role == "Owner")
        {
            return false;
        }

        if (!isSelfLeave && !GroupPermissions.CanRemoveMember(currentMember.Role, targetMember.Role))
        {
            return false;
        }

        var actorName = await GetUserDisplayNameAsync(currentUserId);
        var targetName = await GetUserDisplayNameAsync(userId);
        if (isSelfLeave && currentMember.IsApproved)
        {
            await CreateSystemMessageAsync(group, currentUserId, "leave", $"{actorName} left the group");
        }

        _dbContext.UserGroups.Remove(targetMember);

        var userConversation = await _dbContext.UserConversations
            .FirstOrDefaultAsync(uc => uc.UserId == userId && uc.ConversationId == group.ConversationId);
        if (userConversation != null)
        {
            _dbContext.UserConversations.Remove(userConversation);
        }

        await _dbContext.SaveChangesAsync();
        await _evictor.EvictAsync(group.ConversationId, [userId]);
        if (!isSelfLeave)
        {
            await CreateSystemMessageAsync(group, currentUserId, "remove_member", $"{actorName} removed {targetName} from the group");
        }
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

        var targetMember = group.UserGroups.FirstOrDefault(ug => ug.UserId == userId && !ug.IsBanned && ug.IsApproved);
        if (targetMember == null || targetMember.Role == "Owner")
        {
            return false;
        }

        targetMember.Role = request.Role;
        await _dbContext.SaveChangesAsync();
        var actorName = await GetUserDisplayNameAsync(currentUserId);
        var targetName = await GetUserDisplayNameAsync(userId);
        await CreateSystemMessageAsync(group, currentUserId, "role", $"{actorName} changed {targetName}'s role to {request.Role}");
        return true;
    }

    public async Task<bool> TransferOwnershipAsync(Guid groupId, Guid currentUserId, TransferGroupOwnershipRequest request)
    {
        var group = await _dbContext.Groups
            .Include(g => g.UserGroups)
            .FirstOrDefaultAsync(g => g.Id == groupId && !g.IsDeleted);

        if (group == null || group.OwnerId != currentUserId || request.NewOwnerId == currentUserId)
        {
            return false;
        }

        var currentOwner = group.UserGroups.FirstOrDefault(ug => ug.UserId == currentUserId && ug.Role == "Owner");
        var newOwner = group.UserGroups.FirstOrDefault(ug => ug.UserId == request.NewOwnerId && !ug.IsBanned && ug.IsApproved);
        if (currentOwner == null || newOwner == null)
        {
            return false;
        }

        currentOwner.Role = "Admin";
        newOwner.Role = "Owner";
        group.OwnerId = request.NewOwnerId;
        group.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();
        var actorName = await GetUserDisplayNameAsync(currentUserId);
        var newOwnerName = await GetUserDisplayNameAsync(request.NewOwnerId);
        await CreateSystemMessageAsync(group, currentUserId, "transfer_owner", $"{actorName} transferred ownership to {newOwnerName}");
        return true;
    }

    public async Task<GroupSettingsDto?> UpdateSettingsAsync(Guid groupId, Guid currentUserId, UpdateGroupSettingsRequest request)
    {
        var group = await _dbContext.Groups
            .Include(g => g.Settings)
            .FirstOrDefaultAsync(g => g.Id == groupId && !g.IsDeleted);

        if (group == null || group.OwnerId != currentUserId)
        {
            return null;
        }

        group.Settings ??= new GroupSettings { GroupId = groupId };
        group.Settings.WhoCanSendMessage = request.WhoCanSendMessage;
        group.Settings.WhoCanAddMember = request.WhoCanAddMember;
        group.Settings.WhoCanEditInfo = request.WhoCanEditInfo;
        group.Settings.RequireApprovalToJoin = request.RequireApprovalToJoin;
        group.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();
        var actorName = await GetUserDisplayNameAsync(currentUserId);
        await CreateSystemMessageAsync(group, currentUserId, "settings", $"{actorName} updated group settings");

        return new GroupSettingsDto
        {
            WhoCanSendMessage = group.Settings.WhoCanSendMessage,
            WhoCanAddMember = group.Settings.WhoCanAddMember,
            WhoCanEditInfo = group.Settings.WhoCanEditInfo,
            RequireApprovalToJoin = group.Settings.RequireApprovalToJoin
        };
    }

    public async Task<bool> MuteMemberAsync(Guid groupId, Guid currentUserId, Guid userId, MuteGroupMemberRequest request)
    {
        var group = await _dbContext.Groups
            .Include(g => g.UserGroups)
            .FirstOrDefaultAsync(g => g.Id == groupId && !g.IsDeleted);

        if (group == null) return false;

        var currentMember = group.UserGroups.FirstOrDefault(ug => ug.UserId == currentUserId && !ug.IsBanned && ug.IsApproved);
        var targetMember = group.UserGroups.FirstOrDefault(ug => ug.UserId == userId && !ug.IsBanned);
        if (currentMember == null || targetMember == null || targetMember.Role == "Owner" || !GroupPermissions.CanRemoveMember(currentMember.Role, targetMember.Role))
        {
            return false;
        }

        targetMember.MutedUntil = request.MutedUntil ?? DateTime.MaxValue;
        await _dbContext.SaveChangesAsync();
        var actorName = await GetUserDisplayNameAsync(currentUserId);
        var targetName = await GetUserDisplayNameAsync(userId);
        await CreateSystemMessageAsync(group, currentUserId, "mute", $"{actorName} muted {targetName}");
        return true;
    }

    public async Task<bool> BanMemberAsync(Guid groupId, Guid currentUserId, Guid userId, MuteGroupMemberRequest request)
    {
        var group = await _dbContext.Groups
            .Include(g => g.UserGroups)
            .FirstOrDefaultAsync(g => g.Id == groupId && !g.IsDeleted);

        if (group == null) return false;

        var currentMember = group.UserGroups.FirstOrDefault(ug => ug.UserId == currentUserId && !ug.IsBanned && ug.IsApproved);
        var targetMember = group.UserGroups.FirstOrDefault(ug => ug.UserId == userId);
        if (currentMember == null || targetMember == null || targetMember.Role == "Owner" || !GroupPermissions.CanRemoveMember(currentMember.Role, targetMember.Role))
        {
            return false;
        }

        targetMember.IsBanned = true;
        targetMember.MutedUntil = DateTime.MaxValue;

        var userConversation = await _dbContext.UserConversations
            .FirstOrDefaultAsync(uc => uc.UserId == userId && uc.ConversationId == group.ConversationId);
        if (userConversation != null)
        {
            _dbContext.UserConversations.Remove(userConversation);
        }

        var subscription = await _dbContext.UserChannels
            .Include(uc => uc.Channel)
            .FirstOrDefaultAsync(uc => uc.ChannelId == groupId && uc.UserId == userId);
        if (subscription != null)
        {
            _dbContext.UserChannels.Remove(subscription);
            subscription.Channel.SubscriberCount = Math.Max(0, subscription.Channel.SubscriberCount - 1);
        }

        await _dbContext.SaveChangesAsync();
        await _evictor.EvictAsync(group.ConversationId, [userId]);
        var actorName = await GetUserDisplayNameAsync(currentUserId);
        var targetName = await GetUserDisplayNameAsync(userId);
        await CreateSystemMessageAsync(group, currentUserId, "ban", $"{actorName} banned {targetName}");
        return true;
    }

    public async Task<bool> UnbanMemberAsync(Guid groupId, Guid currentUserId, Guid userId)
    {
        var group = await _dbContext.Groups
            .Include(g => g.UserGroups)
            .FirstOrDefaultAsync(g => g.Id == groupId && !g.IsDeleted);

        if (group == null || !GroupPermissions.IsElevated(group.UserGroups.FirstOrDefault(ug => ug.UserId == currentUserId && !ug.IsBanned && ug.IsApproved)?.Role ?? string.Empty))
        {
            return false;
        }

        var targetMember = group.UserGroups.FirstOrDefault(ug => ug.UserId == userId && ug.IsBanned);
        if (targetMember == null) return false;

        targetMember.IsBanned = false;
        targetMember.MutedUntil = null;
        // A member who was pending before the ban is pending again, without a conversation row.
        if (targetMember.IsApproved
            && !await _dbContext.UserConversations.AnyAsync(uc => uc.UserId == userId && uc.ConversationId == group.ConversationId))
        {
            _dbContext.UserConversations.Add(new UserConversation
            {
                UserId = userId,
                ConversationId = group.ConversationId,
                JoinedAt = DateTime.UtcNow
            });
        }

        await _dbContext.SaveChangesAsync();
        return true;
    }

    public async Task<List<GroupMemberDto>> GetBannedMembersAsync(Guid groupId, Guid currentUserId)
    {
        var canManage = await _dbContext.UserGroups.AnyAsync(ug => ug.GroupId == groupId && ug.UserId == currentUserId && (ug.Role == "Owner" || ug.Role == "Admin") && !ug.IsBanned && ug.IsApproved);
        if (!canManage) return new List<GroupMemberDto>();

        return await _dbContext.UserGroups
            .Include(ug => ug.User)
            .Where(ug => ug.GroupId == groupId && ug.IsBanned)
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

    public async Task<List<GroupMemberDto>> GetPendingMembersAsync(Guid groupId, Guid currentUserId)
    {
        var canManage = await _dbContext.UserGroups.AnyAsync(ug => ug.GroupId == groupId && ug.UserId == currentUserId && (ug.Role == "Owner" || ug.Role == "Admin") && !ug.IsBanned && ug.IsApproved);
        if (!canManage) return new List<GroupMemberDto>();

        return await _dbContext.UserGroups
            .Include(ug => ug.User)
            .Where(ug => ug.GroupId == groupId && !ug.IsBanned && !ug.IsApproved)
            .OrderBy(ug => ug.JoinedAt)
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

    public async Task<bool> ApprovePendingMemberAsync(Guid groupId, Guid currentUserId, Guid userId)
    {
        var group = await _dbContext.Groups.Include(g => g.UserGroups).FirstOrDefaultAsync(g => g.Id == groupId && !g.IsDeleted);
        if (group == null) return false;
        var actor = group.UserGroups.FirstOrDefault(ug => ug.UserId == currentUserId && !ug.IsBanned && ug.IsApproved);
        if (actor == null || !GroupPermissions.IsElevated(actor.Role)) return false;
        var pending = group.UserGroups.FirstOrDefault(ug => ug.UserId == userId && !ug.IsBanned && !ug.IsApproved);
        if (pending == null) return false;

        pending.IsApproved = true;
        var alreadyInConv = await _dbContext.UserConversations.AnyAsync(uc => uc.ConversationId == group.ConversationId && uc.UserId == userId);
        if (!alreadyInConv)
        {
            _dbContext.UserConversations.Add(new UserConversation
            {
                ConversationId = group.ConversationId,
                UserId = userId,
                JoinedAt = DateTime.UtcNow
            });
        }
        await _dbContext.SaveChangesAsync();
        var actorName = await GetUserDisplayNameAsync(userId);
        await CreateSystemMessageAsync(group, userId, "join", $"{actorName} joined the group");
        return true;
    }

    public async Task<bool> RejectPendingMemberAsync(Guid groupId, Guid currentUserId, Guid userId)
    {
        var group = await _dbContext.Groups.Include(g => g.UserGroups).FirstOrDefaultAsync(g => g.Id == groupId && !g.IsDeleted);
        if (group == null) return false;
        var actor = group.UserGroups.FirstOrDefault(ug => ug.UserId == currentUserId && !ug.IsBanned && ug.IsApproved);
        if (actor == null || !GroupPermissions.IsElevated(actor.Role)) return false;
        var pending = group.UserGroups.FirstOrDefault(ug => ug.UserId == userId && !ug.IsApproved);
        if (pending == null) return false;

        _dbContext.UserGroups.Remove(pending);
        await _dbContext.SaveChangesAsync();
        // Safeguard: ChatHub.JoinGroup refuses pending members, so usually there is nothing to evict.
        await _evictor.EvictAsync(group.ConversationId, [userId]);
        return true;
    }

    public async Task<GroupInviteLinkDto?> CreateInviteLinkAsync(Guid groupId, Guid currentUserId, CreateGroupInviteLinkRequest request)
    {
        var group = await _dbContext.Groups.Include(g => g.UserGroups).FirstOrDefaultAsync(g => g.Id == groupId && !g.IsDeleted);
        if (group == null || !GroupPermissions.CanAddMembers(group, currentUserId)) return null;

        var link = new GroupInviteLink
        {
            GroupId = groupId,
            CreatedById = currentUserId,
            Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(18)).ToLowerInvariant(),
            ExpiresAt = request.ExpiresAt,
            MaxUses = request.MaxUses,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.GroupInviteLinks.Add(link);
        await _dbContext.SaveChangesAsync();
        return MapInviteLink(link);
    }

    public async Task<InvitePreviewDto?> GetInvitePreviewAsync(string token, Guid? currentUserId)
    {
        var link = await _dbContext.GroupInviteLinks
            .Include(l => l.Group)
            .ThenInclude(g => g.UserGroups)
            .FirstOrDefaultAsync(l => l.Token == token);

        if (link == null) return null;

        var error = GetInviteError(link, currentUserId);
        return new InvitePreviewDto
        {
            GroupId = link.GroupId,
            Name = link.Group.Name,
            Description = link.Group.Description,
            AvatarUrl = link.Group.AvatarUrl,
            Type = link.Group.Type,
            MemberCount = CountMembers(link.Group),
            CanJoin = error == null,
            Error = error
        };
    }

    public async Task<GroupDto?> JoinByInviteAsync(string token, Guid currentUserId)
    {
        var link = await _dbContext.GroupInviteLinks
            .Include(l => l.Group)
            .ThenInclude(g => g.UserGroups)
            .Include(l => l.Group.Settings)
            .FirstOrDefaultAsync(l => l.Token == token);

        if (link == null || GetInviteError(link, currentUserId) != null)
        {
            return null;
        }

        var existing = link.Group.UserGroups.FirstOrDefault(ug => ug.UserId == currentUserId);
        if (existing != null)
        {
            if (existing.IsBanned) return null;
            if (!existing.IsApproved) return MapPendingToDto(link.Group, existing);
            return await GetGroupAsync(link.GroupId, currentUserId);
        }

        var requireApproval = link.Group.Settings?.RequireApprovalToJoin == true;
        var membership = new UserGroup
        {
            GroupId = link.GroupId,
            UserId = currentUserId,
            Role = "Member",
            JoinedAt = DateTime.UtcNow,
            IsApproved = !requireApproval
        };
        _dbContext.UserGroups.Add(membership);

        if (!requireApproval)
        {
            await AddConversationRowsAsync(link.Group.ConversationId, [currentUserId]);
        }

        link.UsedCount++;
        await _dbContext.SaveChangesAsync();
        var actorName = await GetUserDisplayNameAsync(currentUserId);
        if (!requireApproval)
        {
            await CreateSystemMessageAsync(link.Group, currentUserId, "join", $"{actorName} joined the group");
        }
        else
        {
            _logger.LogInformation("User {UserId} requested to join group {GroupId} (pending approval)", currentUserId, link.GroupId);
            return MapPendingToDto(link.Group, membership);
        }
        return await GetGroupAsync(link.GroupId, currentUserId);
    }

    public async Task<bool> RevokeInviteLinkAsync(Guid groupId, Guid currentUserId, Guid linkId)
    {
        var group = await _dbContext.Groups.Include(g => g.UserGroups).FirstOrDefaultAsync(g => g.Id == groupId && !g.IsDeleted);
        if (group == null || !GroupPermissions.CanAddMembers(group, currentUserId)) return false;

        var link = await _dbContext.GroupInviteLinks.FirstOrDefaultAsync(l => l.Id == linkId && l.GroupId == groupId);
        if (link == null) return false;

        link.IsRevoked = true;
        await _dbContext.SaveChangesAsync();
        return true;
    }

    public async Task<PinnedMessageDto?> PinMessageAsync(Guid groupId, Guid currentUserId, PinMessageRequest request)
    {
        var group = await _dbContext.Groups.Include(g => g.UserGroups).FirstOrDefaultAsync(g => g.Id == groupId && !g.IsDeleted);
        if (group == null || !GroupPermissions.IsElevated(group.UserGroups.FirstOrDefault(ug => ug.UserId == currentUserId && !ug.IsBanned && ug.IsApproved)?.Role ?? string.Empty))
        {
            return null;
        }

        var existing = await _dbContext.PinnedMessages.FirstOrDefaultAsync(p => p.GroupId == groupId && p.MessageId == request.MessageId);
        if (existing != null) return MapPinnedMessage(existing);

        var pin = new PinnedMessage
        {
            GroupId = groupId,
            MessageId = request.MessageId,
            PinnedById = currentUserId,
            PinnedAt = DateTime.UtcNow
        };
        _dbContext.PinnedMessages.Add(pin);
        await _messageService.SetMessagePinnedAsync(request.MessageId, true);
        await _dbContext.SaveChangesAsync();
        var actorName = await GetUserDisplayNameAsync(currentUserId);
        await CreateSystemMessageAsync(group, currentUserId, "pin", $"{actorName} pinned a message");
        return MapPinnedMessage(pin);
    }

    public async Task<bool> UnpinMessageAsync(Guid groupId, Guid currentUserId, string messageId)
    {
        var group = await _dbContext.Groups.Include(g => g.UserGroups).FirstOrDefaultAsync(g => g.Id == groupId && !g.IsDeleted);
        if (group == null || !GroupPermissions.IsElevated(group.UserGroups.FirstOrDefault(ug => ug.UserId == currentUserId && !ug.IsBanned && ug.IsApproved)?.Role ?? string.Empty))
        {
            return false;
        }

        var pin = await _dbContext.PinnedMessages.FirstOrDefaultAsync(p => p.GroupId == groupId && p.MessageId == messageId);
        if (pin == null) return true;

        _dbContext.PinnedMessages.Remove(pin);
        await _messageService.SetMessagePinnedAsync(messageId, false);
        await _dbContext.SaveChangesAsync();
        return true;
    }

    public async Task<List<PinnedMessageDto>> GetPinnedMessagesAsync(Guid groupId, Guid currentUserId)
    {
        var canAccess = await _dbContext.UserGroups.AnyAsync(ug => ug.GroupId == groupId && ug.UserId == currentUserId && !ug.IsBanned && ug.IsApproved);
        if (!canAccess) return new List<PinnedMessageDto>();

        return await _dbContext.PinnedMessages
            .Where(p => p.GroupId == groupId)
            .OrderByDescending(p => p.PinnedAt)
            .Select(p => new PinnedMessageDto
            {
                Id = p.Id,
                GroupId = p.GroupId,
                MessageId = p.MessageId,
                PinnedById = p.PinnedById,
                PinnedAt = p.PinnedAt
            })
            .ToListAsync();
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
        return group.UserGroups.Any(ug => ug.UserId == userId && !ug.IsBanned && ug.IsApproved);
    }


    // Call it before the new member rows are saved. A user can already have a row, and there is one per user and conversation:
    // a channel subscriber's row stays as it is, one left from a rejected request starts again.
    private async Task AddConversationRowsAsync(Guid conversationId, List<Guid> userIds)
    {
        var rows = await _dbContext.UserConversations
            .Where(uc => uc.ConversationId == conversationId && userIds.Contains(uc.UserId))
            .ToListAsync();
        var activeUserIds = await _dbContext.ActiveUserConversations
            .Where(uc => uc.ConversationId == conversationId && userIds.Contains(uc.UserId))
            .Select(uc => uc.UserId)
            .ToListAsync();

        foreach (var userId in userIds.Except(activeUserIds))
        {
            var row = rows.FirstOrDefault(uc => uc.UserId == userId);
            if (row == null)
            {
                row = new UserConversation { ConversationId = conversationId, UserId = userId };
                _dbContext.UserConversations.Add(row);
            }

            row.JoinedAt = DateTime.UtcNow;
            row.UnreadCount = 0;
            row.IsArchived = false;
            row.ArchivedAt = null;
        }
    }

    private async Task CreateSystemMessageAsync(Group group, Guid actorId, string type, string content)
    {
        try
        {
            await _messageService.CreateSystemMessageAsync(actorId, group.ConversationId, type, content);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to create system message for group {GroupId}", group.Id);
        }
    }

    private async Task<string> GetUserDisplayNameAsync(Guid userId)
    {
        return await _dbContext.Users
            .Where(u => u.Id == userId)
            .Select(u => u.DisplayName)
            .FirstOrDefaultAsync() ?? "A member";
    }

    private async Task<List<string>> GetUserDisplayNamesAsync(List<Guid> userIds)
    {
        var names = await _dbContext.Users
            .Where(u => userIds.Contains(u.Id))
            .Select(u => u.DisplayName)
            .ToListAsync();

        return names.Count == 0 ? new List<string> { "members" } : names;
    }

    private static string? GetInviteError(GroupInviteLink link, Guid? currentUserId)
    {
        if (link.IsRevoked) return "Invite link was revoked";
        if (link.ExpiresAt.HasValue && link.ExpiresAt <= DateTime.UtcNow) return "Invite link has expired";
        if (link.MaxUses.HasValue && link.UsedCount >= link.MaxUses.Value) return "Invite link reached its usage limit";
        if (link.Group.IsDeleted) return "Group no longer exists";
        if (currentUserId.HasValue && link.Group.UserGroups.Any(ug => ug.UserId == currentUserId.Value && ug.IsBanned)) return "You are banned from this group";
        return null;
    }

    private static GroupInviteLinkDto MapInviteLink(GroupInviteLink link)
    {
        return new GroupInviteLinkDto
        {
            Id = link.Id,
            GroupId = link.GroupId,
            Token = link.Token,
            ExpiresAt = link.ExpiresAt,
            MaxUses = link.MaxUses,
            UsedCount = link.UsedCount,
            IsRevoked = link.IsRevoked,
            CreatedAt = link.CreatedAt
        };
    }

    private static PinnedMessageDto MapPinnedMessage(PinnedMessage pin)
    {
        return new PinnedMessageDto
        {
            Id = pin.Id,
            GroupId = pin.GroupId,
            MessageId = pin.MessageId,
            PinnedById = pin.PinnedById,
            PinnedAt = pin.PinnedAt
        };
    }

    private static int CountMembers(Group group)
    {
        return group.UserGroups.Count(ug => !ug.IsBanned && ug.IsApproved);
    }

    // For someone who asked to join: what the invite preview shows, plus the identifiers the
    // client needs, without members or settings.
    private static GroupDto MapPendingToDto(Group group, UserGroup membership)
    {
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
            MemberCount = CountMembers(group),
            CurrentUserRole = membership.Role,
            NotificationLevel = membership.NotificationLevel,
            IsPendingApproval = true
        };
    }

    private static GroupDto MapToDto(Group group, Guid currentUserId)
    {
        var currentMember = group.UserGroups.First(ug => ug.UserId == currentUserId);
        var activeMembers = group.UserGroups.Where(ug => !ug.IsBanned && ug.IsApproved).ToList();
        var pendingCount = group.UserGroups.Count(ug => !ug.IsBanned && !ug.IsApproved);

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
            NotificationLevel = currentMember.NotificationLevel,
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
                .ToList(),
            PendingMemberCount = pendingCount
        };
    }

    public async Task<bool> SetNotificationLevelAsync(Guid groupId, Guid currentUserId, string level)
    {
        var allowed = new[] { "All", "MentionOnly", "None" };
        if (!allowed.Contains(level)) return false;

        var membership = await _dbContext.UserGroups
            .FirstOrDefaultAsync(ug => ug.GroupId == groupId && ug.UserId == currentUserId && !ug.IsBanned && ug.IsApproved);
        if (membership == null) return false;

        membership.NotificationLevel = level;
        await _dbContext.SaveChangesAsync();
        return true;
    }
}
