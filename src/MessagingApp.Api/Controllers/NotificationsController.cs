using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MessagingApp.Api.Data;
using MessagingApp.Api.Services;

namespace MessagingApp.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/notifications")]
public class NotificationsController : ControllerBase
{
    private readonly IPushNotificationService _push;
    private readonly MessagingDbContext _db;

    public NotificationsController(IPushNotificationService push, MessagingDbContext db)
    {
        _push = push;
        _db = db;
    }

    public class RegisterTokenRequest
    {
        public string Token { get; set; } = string.Empty;
        public string Platform { get; set; } = "web";
        public string? DeviceName { get; set; }
    }

    [HttpPost("register-token")]
    public async Task<IActionResult> RegisterToken([FromBody] RegisterTokenRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            return BadRequest(new { error = "Token is required" });
        }

        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await _push.RegisterTokenAsync(userId, request.Token, request.Platform, request.DeviceName);
        return Ok(new { success = true });
    }

    [HttpDelete("unregister-token")]
    public async Task<IActionResult> UnregisterToken([FromQuery] string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return BadRequest();
        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await _push.UnregisterTokenAsync(userId, token);
        return Ok(new { success = true });
    }

    [HttpGet("tokens")]
    public async Task<IActionResult> ListTokens()
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized();

        var tokens = await _db.DeviceTokens
            .Where(t => t.UserId == userId)
            .Select(t => new { t.Id, t.Platform, t.DeviceName, t.CreatedAt, t.LastUsedAt })
            .ToListAsync();

        return Ok(tokens);
    }

    private Guid GetUserId()
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(sub, out var id) ? id : Guid.Empty;
    }
}
