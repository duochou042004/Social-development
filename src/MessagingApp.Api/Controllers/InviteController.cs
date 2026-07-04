using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Hubs;
using MessagingApp.Api.Services;

namespace MessagingApp.Api.Controllers;

[ApiController]
[Route("api/invite")]
public class InviteController : ControllerBase
{
    private readonly IGroupService _groupService;
    private readonly IHubContext<ChatHub> _hubContext;
    private readonly IConnectionRegistry _connectionRegistry;

    public InviteController(IGroupService groupService, IHubContext<ChatHub> hubContext, IConnectionRegistry connectionRegistry)
    {
        _groupService = groupService;
        _hubContext = hubContext;
        _connectionRegistry = connectionRegistry;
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
        if (group != null)
        {
            await NotifyGroupAsync(group, "ConversationAdded", group);
            await NotifyGroupAsync(group, "MemberAdded", new { GroupId = group.Id, UserIds = new[] { userId.Value } });
        }
        return group == null ? BadRequest(new { message = "Cannot join with this invite link" }) : Ok(group);
    }

    private async Task NotifyGroupAsync(GroupDto group, string eventName, object payload)
    {
        await _hubContext.Clients.Group($"conversation:{group.ConversationId}").SendAsync(eventName, payload);
        foreach (var member in group.Members)
        {
            var connectionId = _connectionRegistry.TryGetConnection(member.UserId, out var conn) ? conn : null;
            if (!string.IsNullOrWhiteSpace(connectionId))
            {
                await _hubContext.Clients.Client(connectionId).SendAsync(eventName, payload);
            }
        }
    }

    private Guid? GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        return userIdClaim != null && Guid.TryParse(userIdClaim.Value, out var userId) ? userId : null;
    }
}
