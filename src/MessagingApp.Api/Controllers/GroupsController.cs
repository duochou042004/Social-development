using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Hubs;
using MessagingApp.Api.Services;

namespace MessagingApp.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/groups")]
public class GroupsController : ControllerBase
{
    private readonly IGroupService _groupService;
    private readonly IHubContext<ChatHub> _hubContext;
    private readonly IConnectionRegistry _connectionRegistry;
    private readonly ILogger<GroupsController> _logger;

    public GroupsController(IGroupService groupService, IHubContext<ChatHub> hubContext, IConnectionRegistry connectionRegistry, ILogger<GroupsController> logger)
    {
        _groupService = groupService;
        _hubContext = hubContext;
        _connectionRegistry = connectionRegistry;
        _logger = logger;
    }

    [HttpPost]
    public async Task<ActionResult<GroupDto>> CreateGroup([FromBody] CreateGroupRequest request)
    {
        try
        {
            var userId = GetUserId();
            if (userId == null) return Unauthorized();

            var group = await _groupService.CreateGroupAsync(userId.Value, request);
            if (group == null)
            {
                return BadRequest(new { message = "Failed to create group" });
            }

            await NotifyConversationAddedAsync(group);

            return CreatedAtAction(nameof(GetGroup), new { id = group.Id }, group);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating group");
            return StatusCode(500, new { message = "Failed to create group" });
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GroupDto>> GetGroup(Guid id)
    {
        try
        {
            var userId = GetUserId();
            if (userId == null) return Unauthorized();

            var group = await _groupService.GetGroupAsync(id, userId.Value);
            if (group == null)
            {
                return NotFound(new { message = "Group not found" });
            }

            return Ok(group);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting group {GroupId}", id);
            return StatusCode(500, new { message = "Failed to retrieve group" });
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<GroupDto>> UpdateGroup(Guid id, [FromBody] UpdateGroupRequest request)
    {
        try
        {
            var userId = GetUserId();
            if (userId == null) return Unauthorized();

            var group = await _groupService.UpdateGroupAsync(id, userId.Value, request);
            if (group == null)
            {
                return Forbid();
            }

            await NotifyGroupAsync(group, "GroupUpdated", group);

            return Ok(group);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating group {GroupId}", id);
            return StatusCode(500, new { message = "Failed to update group" });
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteGroup(Guid id)
    {
        try
        {
            var userId = GetUserId();
            if (userId == null) return Unauthorized();

            var groupBeforeDelete = await _groupService.GetGroupAsync(id, userId.Value);
            var deleted = await _groupService.DeleteGroupAsync(id, userId.Value);
            if (!deleted)
            {
                return Forbid();
            }

            if (groupBeforeDelete != null)
            {
                await NotifyGroupAsync(groupBeforeDelete, "GroupDeleted", id);
            }

            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting group {GroupId}", id);
            return StatusCode(500, new { message = "Failed to delete group" });
        }
    }

    [HttpGet("{id:guid}/members")]
    public async Task<ActionResult<List<GroupMemberDto>>> GetMembers(Guid id, [FromQuery] int skip = 0, [FromQuery] int limit = 50)
    {
        try
        {
            var userId = GetUserId();
            if (userId == null) return Unauthorized();

            var members = await _groupService.GetMembersAsync(id, userId.Value, skip, limit);
            return Ok(members);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting group members {GroupId}", id);
            return StatusCode(500, new { message = "Failed to retrieve group members" });
        }
    }

    [HttpPost("{id:guid}/members")]
    public async Task<IActionResult> AddMembers(Guid id, [FromBody] AddGroupMembersRequest request)
    {
        try
        {
            var userId = GetUserId();
            if (userId == null) return Unauthorized();

            var added = await _groupService.AddMembersAsync(id, userId.Value, request);
            if (!added)
            {
                return Forbid();
            }

            var group = await _groupService.GetGroupAsync(id, userId.Value);
            if (group != null)
            {
                await NotifyConversationAddedAsync(group);
                await NotifyGroupAsync(group, "MemberAdded", new { GroupId = id, UserIds = request.UserIds });
            }

            return Ok(new { message = "Members added successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding group members {GroupId}", id);
            return StatusCode(500, new { message = "Failed to add group members" });
        }
    }

    [HttpDelete("{id:guid}/members/{userId:guid}")]
    public async Task<IActionResult> RemoveMember(Guid id, Guid userId)
    {
        try
        {
            var currentUserId = GetUserId();
            if (currentUserId == null) return Unauthorized();

            var removed = await _groupService.RemoveMemberAsync(id, currentUserId.Value, userId);
            if (!removed)
            {
                return Forbid();
            }

            await NotifyUserAsync(userId, "GroupRemoved", id);
            await NotifyGroupIdAsync(id, currentUserId.Value, "MemberRemoved", new { GroupId = id, UserId = userId });

            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing group member {GroupId} {UserId}", id, userId);
            return StatusCode(500, new { message = "Failed to remove group member" });
        }
    }

    [HttpPut("{id:guid}/members/{userId:guid}/role")]
    public async Task<IActionResult> UpdateMemberRole(Guid id, Guid userId, [FromBody] UpdateGroupMemberRoleRequest request)
    {
        try
        {
            var currentUserId = GetUserId();
            if (currentUserId == null) return Unauthorized();

            var updated = await _groupService.UpdateMemberRoleAsync(id, currentUserId.Value, userId, request);
            if (!updated) return Forbid();

            await NotifyGroupIdAsync(id, currentUserId.Value, "GroupUpdated", new { Id = id });

            return Ok(new { message = "Member role updated successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating group member role {GroupId} {UserId}", id, userId);
            return StatusCode(500, new { message = "Failed to update member role" });
        }
    }

    [HttpPut("{id:guid}/owner")]
    public async Task<IActionResult> TransferOwnership(Guid id, [FromBody] TransferGroupOwnershipRequest request)
    {
        var currentUserId = GetUserId();
        if (currentUserId == null) return Unauthorized();

        var updated = await _groupService.TransferOwnershipAsync(id, currentUserId.Value, request);
        if (updated)
        {
            await NotifyGroupIdAsync(id, currentUserId.Value, "GroupUpdated", new { Id = id });
        }
        return updated ? Ok(new { message = "Ownership transferred successfully" }) : Forbid();
    }

    [HttpPut("{id:guid}/settings")]
    public async Task<ActionResult<GroupSettingsDto>> UpdateSettings(Guid id, [FromBody] UpdateGroupSettingsRequest request)
    {
        var currentUserId = GetUserId();
        if (currentUserId == null) return Unauthorized();

        var settings = await _groupService.UpdateSettingsAsync(id, currentUserId.Value, request);
        if (settings != null)
        {
            await NotifyGroupIdAsync(id, currentUserId.Value, "GroupSettingsUpdated", new { GroupId = id, Settings = settings });
        }
        return settings == null ? Forbid() : Ok(settings);
    }

    [HttpPost("{id:guid}/members/{userId:guid}/mute")]
    public async Task<IActionResult> MuteMember(Guid id, Guid userId, [FromBody] MuteGroupMemberRequest request)
    {
        var currentUserId = GetUserId();
        if (currentUserId == null) return Unauthorized();

        var muted = await _groupService.MuteMemberAsync(id, currentUserId.Value, userId, request);
        if (muted)
        {
            await NotifyUserAsync(userId, "GroupNotification", new { GroupId = id, Type = "Muted", request.Reason, request.MutedUntil });
            await NotifyGroupIdAsync(id, currentUserId.Value, "GroupUpdated", new { Id = id });
        }
        return muted ? Ok(new { message = "Member muted successfully" }) : Forbid();
    }

    [HttpPost("{id:guid}/members/{userId:guid}/ban")]
    public async Task<IActionResult> BanMember(Guid id, Guid userId, [FromBody] MuteGroupMemberRequest request)
    {
        var currentUserId = GetUserId();
        if (currentUserId == null) return Unauthorized();

        var banned = await _groupService.BanMemberAsync(id, currentUserId.Value, userId, request);
        if (banned)
        {
            await NotifyUserAsync(userId, "GroupNotification", new { GroupId = id, Type = "Banned", request.Reason });
            await NotifyUserAsync(userId, "GroupRemoved", id);
            await NotifyGroupIdAsync(id, currentUserId.Value, "MemberRemoved", new { GroupId = id, UserId = userId });
        }
        return banned ? Ok(new { message = "Member banned successfully" }) : Forbid();
    }

    [HttpPost("{id:guid}/members/{userId:guid}/unban")]
    public async Task<IActionResult> UnbanMember(Guid id, Guid userId)
    {
        var currentUserId = GetUserId();
        if (currentUserId == null) return Unauthorized();

        var unbanned = await _groupService.UnbanMemberAsync(id, currentUserId.Value, userId);
        if (unbanned)
        {
            await NotifyGroupIdAsync(id, currentUserId.Value, "GroupUpdated", new { Id = id });
        }
        return unbanned ? Ok(new { message = "Member unbanned successfully" }) : Forbid();
    }

    [HttpGet("{id:guid}/banned-members")]
    public async Task<ActionResult<List<GroupMemberDto>>> GetBannedMembers(Guid id)
    {
        var currentUserId = GetUserId();
        if (currentUserId == null) return Unauthorized();

        var members = await _groupService.GetBannedMembersAsync(id, currentUserId.Value);
        return Ok(members);
    }

    [HttpGet("{id:guid}/pending-members")]
    public async Task<ActionResult<List<GroupMemberDto>>> GetPendingMembers(Guid id)
    {
        var currentUserId = GetUserId();
        if (currentUserId == null) return Unauthorized();
        var members = await _groupService.GetPendingMembersAsync(id, currentUserId.Value);
        return Ok(members);
    }

    [HttpPost("{id:guid}/pending-members/{userId:guid}/approve")]
    public async Task<IActionResult> ApprovePendingMember(Guid id, Guid userId)
    {
        var currentUserId = GetUserId();
        if (currentUserId == null) return Unauthorized();
        var ok = await _groupService.ApprovePendingMemberAsync(id, currentUserId.Value, userId);
        return ok ? Ok(new { message = "Member approved" }) : Forbid();
    }

    [HttpPost("{id:guid}/pending-members/{userId:guid}/reject")]
    public async Task<IActionResult> RejectPendingMember(Guid id, Guid userId)
    {
        var currentUserId = GetUserId();
        if (currentUserId == null) return Unauthorized();
        var ok = await _groupService.RejectPendingMemberAsync(id, currentUserId.Value, userId);
        return ok ? Ok(new { message = "Member rejected" }) : Forbid();
    }

    [HttpPost("{id:guid}/invite-links")]
    public async Task<ActionResult<GroupInviteLinkDto>> CreateInviteLink(Guid id, [FromBody] CreateGroupInviteLinkRequest request)
    {
        var currentUserId = GetUserId();
        if (currentUserId == null) return Unauthorized();

        var link = await _groupService.CreateInviteLinkAsync(id, currentUserId.Value, request);
        return link == null ? Forbid() : Ok(link);
    }

    [HttpDelete("{id:guid}/invite-links/{linkId:guid}")]
    public async Task<IActionResult> RevokeInviteLink(Guid id, Guid linkId)
    {
        var currentUserId = GetUserId();
        if (currentUserId == null) return Unauthorized();

        var revoked = await _groupService.RevokeInviteLinkAsync(id, currentUserId.Value, linkId);
        return revoked ? NoContent() : Forbid();
    }

    [HttpGet("{id:guid}/pins")]
    public async Task<ActionResult<List<PinnedMessageDto>>> GetPinnedMessages(Guid id)
    {
        var currentUserId = GetUserId();
        if (currentUserId == null) return Unauthorized();

        var pins = await _groupService.GetPinnedMessagesAsync(id, currentUserId.Value);
        return Ok(pins);
    }

    [HttpPost("{id:guid}/pins")]
    public async Task<ActionResult<PinnedMessageDto>> PinMessage(Guid id, [FromBody] PinMessageRequest request)
    {
        var currentUserId = GetUserId();
        if (currentUserId == null) return Unauthorized();

        var pin = await _groupService.PinMessageAsync(id, currentUserId.Value, request);
        if (pin != null)
        {
            await NotifyGroupIdAsync(id, currentUserId.Value, "MessagePinned", pin);
        }
        return pin == null ? Forbid() : Ok(pin);
    }

    [HttpDelete("{id:guid}/pins/{messageId}")]
    public async Task<IActionResult> UnpinMessage(Guid id, string messageId)
    {
        var currentUserId = GetUserId();
        if (currentUserId == null) return Unauthorized();

        var unpinned = await _groupService.UnpinMessageAsync(id, currentUserId.Value, messageId);
        if (unpinned)
        {
            await NotifyGroupIdAsync(id, currentUserId.Value, "MessageUnpinned", new { GroupId = id, MessageId = messageId });
        }
        return unpinned ? NoContent() : Forbid();
    }

    private async Task NotifyConversationAddedAsync(GroupDto group)
    {
        await NotifyGroupAsync(group, "ConversationAdded", group);
    }

    private async Task NotifyGroupAsync(GroupDto group, string eventName, object payload)
    {
        await _hubContext.Clients.Group($"conversation:{group.ConversationId}").SendAsync(eventName, payload);

        // group.Members is paginated (Take(20) inside MapToDto) so we MUST fetch the
        // full active member list to ensure no member is silently skipped during
        // realtime fan-out (e.g. when a group is created with > 20 members or when
        // members beyond the first page need to receive ConversationAdded).
        var notifiedUserIds = new HashSet<Guid>();
        const int pageSize = 100;
        var skip = 0;
        while (true)
        {
            var page = await _groupService.GetMembersAsync(group.Id, group.OwnerId, skip, pageSize);
            if (page.Count == 0) break;
            foreach (var member in page)
            {
                if (notifiedUserIds.Add(member.UserId))
                {
                    await NotifyUserAsync(member.UserId, eventName, payload);
                }
            }
            if (page.Count < pageSize) break;
            skip += pageSize;
        }
    }

    private async Task NotifyGroupIdAsync(Guid groupId, Guid currentUserId, string eventName, object payload)
    {
        var group = await _groupService.GetGroupAsync(groupId, currentUserId);
        if (group != null)
        {
            await NotifyGroupAsync(group, eventName, payload);
        }
    }

    private async Task NotifyUserAsync(Guid userId, string eventName, object payload)
    {
        var connectionId = _connectionRegistry.TryGetConnection(userId, out var conn) ? conn : null;
        if (!string.IsNullOrWhiteSpace(connectionId))
        {
            await _hubContext.Clients.Client(connectionId).SendAsync(eventName, payload);
        }
    }

    [HttpPut("{id:guid}/notification-level")]
    public async Task<IActionResult> SetNotificationLevel(Guid id, [FromBody] SetGroupNotificationLevelRequest request)
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized();

        var ok = await _groupService.SetNotificationLevelAsync(id, userId.Value, request.Level);
        return ok ? Ok(new { success = true, level = request.Level })
                  : BadRequest(new { message = "Invalid notification level or not a member" });
    }

    private Guid? GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim != null && Guid.TryParse(userIdClaim.Value, out var userId))
        {
            return userId;
        }

        return null;
    }
}
