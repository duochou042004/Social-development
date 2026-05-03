using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Services;

namespace MessagingApp.Api.Controllers;

[ApiController]
[Route("api/invite")]
public class InviteController : ControllerBase
{
    private readonly IGroupService _groupService;

    public InviteController(IGroupService groupService)
    {
        _groupService = groupService;
    }

    [HttpGet("{token}")]
    public async Task<ActionResult<InvitePreviewDto>> GetPreview(string token)
    {
        var preview = await _groupService.GetInvitePreviewAsync(token, GetUserId());
        return preview == null ? NotFound(new { message = "Invite link not found" }) : Ok(preview);
    }

    [Authorize]
    [HttpPost("{token}/join")]
    public async Task<ActionResult<GroupDto>> Join(string token)
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized();

        var group = await _groupService.JoinByInviteAsync(token, userId.Value);
        return group == null ? BadRequest(new { message = "Cannot join with this invite link" }) : Ok(group);
    }

    private Guid? GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        return userIdClaim != null && Guid.TryParse(userIdClaim.Value, out var userId) ? userId : null;
    }
}
