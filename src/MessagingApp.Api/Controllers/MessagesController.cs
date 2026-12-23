using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using MessagingApp.Api.Services;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace MessagingApp.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class MessagesController : ControllerBase
{
    private readonly IMessageService _messageService;
    private readonly IConversationService _conversationService;
    private readonly MessageDeliveryService _delivery;
    private readonly IHubContext<ChatHub> _hubContext;
    private readonly ILogger<MessagesController> _logger;

    public MessagesController(
        IMessageService messageService, 
        IConversationService conversationService,
        MessageDeliveryService delivery,
        IHubContext<ChatHub> hubContext,
        ILogger<MessagesController> logger)
    {
        _messageService = messageService;
        _conversationService = conversationService;
        _delivery = delivery;
        _hubContext = hubContext;
        _logger = logger;
    }

    [HttpGet("{conversationId}")]
    public async Task<IActionResult> GetMessages(Guid conversationId, [FromQuery] int skip = 0, [FromQuery] int limit = 50)
    {
        try
        {
            var userId = GetUserId();
            if (userId == null) return Unauthorized();

            if (!await _messageService.CanAccessConversationAsync(userId.Value, conversationId))
            {
                return Forbid();
            }

            var messages = await _messageService.GetConversationMessagesAsync(conversationId, userId.Value, skip, limit);
            return Ok(messages);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting messages");
            return StatusCode(500, new { message = "Failed to retrieve messages" });
        }
    }

    [HttpGet("{conversationId}/search")]
    public async Task<IActionResult> SearchMessages(Guid conversationId, [FromQuery] string? q, [FromQuery] int limit = 50, [FromQuery] Guid? senderId = null, [FromQuery] string? type = null)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(q) && !senderId.HasValue && string.IsNullOrWhiteSpace(type))
            {
                return BadRequest(new { message = "Search query or filter is required" });
            }

            var userId = GetUserId();
            if (userId == null) return Unauthorized();

            var conversation = await _conversationService.GetConversationByIdAsync(conversationId, userId.Value);
            if (conversation == null)
            {
                return Forbid();
            }

            var messages = await _messageService.SearchMessagesAsync(conversationId, q ?? string.Empty, limit, senderId, type);
            return Ok(messages);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error searching messages");
            return StatusCode(500, new { message = "Failed to search messages" });
        }
    }

    [HttpPut("{messageId}")]
    public async Task<IActionResult> EditMessage(string messageId, [FromBody] EditMessageRequest request)
    {
        try
        {
            var userId = GetUserId();
            if (userId == null) return Unauthorized();

            var message = await _messageService.EditMessageAsync(messageId, userId.Value, request.Content);
            
            if (message == null)
            {
                return BadRequest(new { message = "Cannot edit message. Either it doesn't exist, you're not the sender, it's not a text message, or the 15-minute edit window has passed." });
            }

            return Ok(message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error editing message");
            return StatusCode(500, new { message = "Failed to edit message" });
        }
    }

    [HttpDelete("{messageId}")]
    public async Task<IActionResult> DeleteMessage(string messageId, [FromQuery] bool deleteForEveryone = false)
    {
        try
        {
            var userId = GetUserId();
            if (userId == null) return Unauthorized();

            var result = await _messageService.DeleteMessageAsync(messageId, userId.Value, deleteForEveryone);
            
            if (!result)
            {
                return BadRequest(new { message = "Cannot delete message. Either it doesn't exist or you don't have permission." });
            }

            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting message");
            return StatusCode(500, new { message = "Failed to delete message" });
        }
    }

    [HttpPost("{messageId}/react")]
    public async Task<IActionResult> AddReaction(string messageId, [FromBody] AddReactionRequest request)
    {
        try
        {
            var userId = GetUserId();
            if (userId == null) return Unauthorized();

            var message = await _messageService.AddReactionAsync(messageId, userId.Value, request.Emoji);
            
            if (message == null)
            {
                return NotFound(new { message = "Message not found" });
            }

            return Ok(message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding reaction");
            return StatusCode(500, new { message = "Failed to add reaction" });
        }
    }

    [HttpDelete("{messageId}/react")]
    public async Task<IActionResult> RemoveReaction(string messageId, [FromQuery] string emoji)
    {
        try
        {
            var userId = GetUserId();
            if (userId == null) return Unauthorized();

            var message = await _messageService.RemoveReactionAsync(messageId, userId.Value, emoji);
            
            if (message == null)
            {
                return NotFound(new { message = "Message not found" });
            }

            return Ok(message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing reaction");
            return StatusCode(500, new { message = "Failed to remove reaction" });
        }
    }

    [HttpPost("{messageId}/forward")]
    public async Task<IActionResult> ForwardMessage(string messageId, [FromBody] ForwardMessageRequest request)
    {
        try
        {
            var userId = GetUserId();
            if (userId == null) return Unauthorized();

            var outcome = await _delivery.ForwardAsync(
                _hubContext.Clients, _hubContext.Clients.User(userId.Value.ToString()), userId.Value, messageId, request.ConversationIds, request.Comment);
            if (outcome.Error != null)
            {
                return outcome.Error == MessageDeliveryService.MessageNotFound
                    ? NotFound(new { message = outcome.Error })
                    : Forbid();
            }

            if (outcome.Failed && outcome.Messages.Count == 0)
            {
                return StatusCode(500, new { message = "Failed to forward message" });
            }

            // Targets that did not get the message are left out.
            return Ok(outcome.Messages);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error forwarding message");
            return StatusCode(500, new { message = "Failed to forward message" });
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
