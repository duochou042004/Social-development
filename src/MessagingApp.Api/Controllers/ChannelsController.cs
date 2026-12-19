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
[Route("api/channels")]
public class ChannelsController : ControllerBase
{
    private readonly IChannelService _channelService;
    private readonly IHubContext<ChatHub> _hubContext;
    private readonly IConnectionRegistry _connectionRegistry;

    public ChannelsController(IChannelService channelService, IHubContext<ChatHub> hubContext, IConnectionRegistry connectionRegistry)
    {
        _channelService = channelService;
        _hubContext = hubContext;
        _connectionRegistry = connectionRegistry;
    }

    [HttpPost]
    public async Task<ActionResult<ChannelDto>> CreateChannel([FromBody] CreateChannelRequest request)
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized();

        var channel = await _channelService.CreateChannelAsync(userId.Value, request);
        if (channel != null)
        {
            await NotifyUserAsync(userId.Value, "ConversationAdded", channel);
        }
        return channel == null ? BadRequest(new { message = "Cannot create channel. Channel name may already exist." }) : CreatedAtAction(nameof(GetChannel), new { id = channel.Id }, channel);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ChannelDto>> GetChannel(Guid id)
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized();

        var channel = await _channelService.GetChannelAsync(id, userId.Value);
        return channel == null ? NotFound(new { message = "Channel not found" }) : Ok(channel);
    }

    [HttpGet("explore")]
    public async Task<ActionResult<List<ChannelDto>>> Explore([FromQuery] string? q, [FromQuery] string? category, [FromQuery] int skip = 0, [FromQuery] int limit = 50)
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized();

        var channels = await _channelService.ExploreChannelsAsync(userId.Value, q, category, skip, limit);
        return Ok(channels);
    }

    [HttpGet("search")]
    public async Task<ActionResult<List<ChannelDto>>> Search([FromQuery] string q, [FromQuery] int skip = 0, [FromQuery] int limit = 50)
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized();

        var channels = await _channelService.ExploreChannelsAsync(userId.Value, q, null, skip, limit);
        return Ok(channels);
    }

    [HttpPost("{id:guid}/subscribe")]
    public async Task<IActionResult> Subscribe(Guid id)
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized();

        var subscribed = await _channelService.SubscribeAsync(id, userId.Value);
        if (subscribed)
        {
            var channel = await _channelService.GetChannelAsync(id, userId.Value);
            if (channel != null)
            {
                await NotifyUserAsync(userId.Value, "ConversationAdded", channel);
                await _hubContext.Clients.Group($"conversation:{channel.ConversationId}").SendAsync("ChannelUpdated", channel);
            }
        }
        return subscribed ? Ok(new { message = "Subscribed successfully" }) : BadRequest(new { message = "Cannot subscribe" });
    }

    [HttpDelete("{id:guid}/subscribe")]
    public async Task<IActionResult> Unsubscribe(Guid id)
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized();

        var unsubscribed = await _channelService.UnsubscribeAsync(id, userId.Value);
        if (unsubscribed)
        {
            await NotifyUserAsync(userId.Value, "GroupRemoved", id);
        }
        return unsubscribed ? NoContent() : BadRequest(new { message = "Cannot unsubscribe" });
    }

    [HttpPost("{id:guid}/posts")]
    public async Task<ActionResult<MessageDto>> CreatePost(Guid id, [FromBody] ChannelPostRequest request)
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized();

        MessageDto? post;
        try
        {
            post = await _channelService.CreatePostAsync(id, userId.Value, request);
        }
        catch (ArgumentException ex)
        {
            // Rejected content, media or reply target (F-04): a client error, not a 500.
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid channel post.", detail: ex.Message);
        }
        if (post != null && !post.IsScheduled)
        {
            await _hubContext.Clients.Group($"conversation:{post.ConversationId}").SendAsync("ChannelPostPublished", post.ConversationId, post);
        }
        return post == null ? Forbid() : Ok(post);
    }

    [HttpPost("{id:guid}/posts/{postId}/view")]
    public async Task<IActionResult> TrackView(Guid id, string postId)
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized();

        var tracked = await _channelService.TrackViewAsync(id, postId, userId.Value);
        if (tracked)
        {
            var channel = await _channelService.GetChannelAsync(id, userId.Value);
            if (channel != null)
            {
                await _hubContext.Clients.Group($"conversation:{channel.ConversationId}").SendAsync("PostViewed", new { ChannelId = id, PostId = postId, UserId = userId.Value });
            }
        }
        return tracked ? Ok(new { message = "View tracked" }) : BadRequest(new { message = "Cannot track view" });
    }

    private async Task NotifyUserAsync(Guid userId, string eventName, object payload)
    {
        var connectionId = _connectionRegistry.TryGetConnection(userId, out var conn) ? conn : null;
        if (!string.IsNullOrWhiteSpace(connectionId))
        {
            await _hubContext.Clients.Client(connectionId).SendAsync(eventName, payload);
        }
    }

    private Guid? GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        return userIdClaim != null && Guid.TryParse(userIdClaim.Value, out var userId) ? userId : null;
    }
}
