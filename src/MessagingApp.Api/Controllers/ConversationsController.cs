using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using MessagingApp.Api.Services;
using MessagingApp.Api.DTOs;

namespace MessagingApp.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class ConversationsController : ControllerBase
{
    private readonly IConversationService _conversationService;
    private readonly ILogger<ConversationsController> _logger;

    public ConversationsController(
        IConversationService conversationService,
        ILogger<ConversationsController> logger)
    {
        _conversationService = conversationService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> GetConversations()
    {
        var userId = GetUserId();
        if (!userId.HasValue)
        {
            return Unauthorized();
        }

        try
        {
            var conversations = await _conversationService.GetUserConversationsAsync(userId.Value);
            return Ok(conversations);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting conversations");
            return StatusCode(500, new { message = "Failed to retrieve conversations" });
        }
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetConversation(Guid id)
    {
        var userId = GetUserId();
        if (!userId.HasValue)
        {
            return Unauthorized();
        }

        try
        {
            var conversation = await _conversationService.GetConversationByIdAsync(id, userId.Value);

            if (conversation == null)
            {
                return NotFound();
            }

            return Ok(conversation);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting conversation");
            return StatusCode(500, new { message = "Failed to retrieve conversation" });
        }
    }

    [HttpPost]
    public async Task<IActionResult> CreateConversation([FromBody] CreateConversationRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var userId = GetUserId();
        if (!userId.HasValue)
        {
            return Unauthorized();
        }

        try
        {
            var conversation = await _conversationService.CreateConversationAsync(userId.Value, request);

            if (conversation == null)
            {
                return BadRequest(new { message = "Failed to create conversation" });
            }

            return CreatedAtAction(nameof(GetConversation), new { id = conversation.Id }, conversation);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating conversation");
            return StatusCode(500, new { message = "Failed to create conversation" });
        }
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> ArchiveConversation(Guid id)
    {
        var userId = GetUserId();
        if (!userId.HasValue)
        {
            return Unauthorized();
        }

        try
        {
            var archived = await _conversationService.ArchiveConversationAsync(
                id,
                userId.Value);

            return archived ? NoContent() : NotFound();
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error archiving conversation {ConversationId}",
                id);
            return StatusCode(
                500,
                new { message = "Failed to archive conversation" });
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
