using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using MessagingApp.Api.Configuration;
using MessagingApp.Api.Data;
using MessagingApp.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MessagingApp.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/notifications")]
public class NotificationsController : ControllerBase
{
    private readonly IWebPushSubscriptionService _subscriptions;
    private readonly MessagingDbContext _db;
    private readonly WebPushSettings _settings;

    public NotificationsController(
        IWebPushSubscriptionService subscriptions,
        MessagingDbContext db,
        IOptions<WebPushSettings> settings)
    {
        _subscriptions = subscriptions;
        _db = db;
        _settings = settings.Value;
    }

    public sealed class RegisterWebPushRequest
    {
        [Required]
        [StringLength(2048)]
        public string Endpoint { get; set; } = string.Empty;

        [Required]
        [StringLength(255)]
        public string P256dh { get; set; } = string.Empty;

        [Required]
        [StringLength(255)]
        public string Auth { get; set; } = string.Empty;

        [StringLength(200)]
        public string? DeviceName { get; set; }
    }

    public sealed class UnregisterWebPushRequest
    {
        [Required]
        [StringLength(2048)]
        public string Endpoint { get; set; } = string.Empty;
    }

    [HttpGet("web-push/configuration")]
    public IActionResult GetWebPushConfiguration()
        => Ok(new
        {
            isConfigured = _settings.IsConfigured,
            publicKey = _settings.IsConfigured
                ? _settings.PublicKey
                : null,
        });

    [HttpPost("web-push/subscriptions")]
    public async Task<IActionResult> RegisterWebPush(
        [FromBody] RegisterWebPushRequest request)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        if (!_settings.IsConfigured)
        {
            return Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Web Push is not configured");
        }

        var input = new WebPushSubscriptionInput(
            request.Endpoint,
            request.P256dh,
            request.Auth,
            request.DeviceName);
        var validationError = _subscriptions.Validate(input);
        if (validationError != null)
        {
            return BadRequest(new { error = validationError });
        }

        var subscription = await _subscriptions.RegisterAsync(userId, input);
        return Ok(new { subscription.Id });
    }

    [HttpDelete("web-push/subscriptions")]
    public async Task<IActionResult> UnregisterWebPush(
        [FromBody] UnregisterWebPushRequest request)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        await _subscriptions.UnregisterAsync(userId, request.Endpoint);
        return NoContent();
    }

    [HttpGet("web-push/subscriptions")]
    public async Task<IActionResult> ListWebPushSubscriptions()
    {
        var userId = GetUserId();
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        var subscriptions = await _db.WebPushSubscriptions
            .AsNoTracking()
            .Where(item => item.UserId == userId)
            .OrderByDescending(item => item.LastUsedAt)
            .Select(item => new
            {
                item.Id,
                item.DeviceName,
                item.CreatedAt,
                item.LastUsedAt,
            })
            .ToListAsync();

        return Ok(subscriptions);
    }

    private Guid GetUserId()
    {
        var subject = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        return Guid.TryParse(subject, out var id)
            ? id
            : Guid.Empty;
    }
}
