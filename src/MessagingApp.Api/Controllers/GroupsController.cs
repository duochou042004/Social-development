using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Services;

namespace MessagingApp.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/groups")]
public class GroupsController : ControllerBase
{
    private readonly IGroupService _groupService;
    private readonly ILogger<GroupsController> _logger;

    public GroupsController(IGroupService groupService, ILogger<GroupsController> logger)
    {
        _groupService = groupService;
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

            var deleted = await _groupService.DeleteGroupAsync(id, userId.Value);
            if (!deleted)
            {
                return Forbid();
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
            if (!updated)
            {
                return Forbid();
            }

            return Ok(new { message = "Member role updated successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating group member role {GroupId} {UserId}", id, userId);
            return StatusCode(500, new { message = "Failed to update member role" });
        }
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
