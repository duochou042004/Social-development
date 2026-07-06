using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Distributed;
using MessagingApp.Api.Services;

namespace MessagingApp.Api.Controllers;

// Test-support endpoints for automated E2E tests (Playwright). These are NEVER
// available in Production or Staging: every action returns 404 unless the app is
// running under the Development or Testing environment. This lets E2E tests
// complete the email-OTP auth flow deterministically without a real inbox, while
// guaranteeing the surface cannot be reached in a deployed environment.
[ApiController]
[Route("api/testing")]
[ApiExplorerSettings(IgnoreApi = true)]
public class TestingSupportController : ControllerBase
{
    private readonly IHostEnvironment _environment;
    private readonly IDistributedCache _cache;

    public TestingSupportController(IHostEnvironment environment, IDistributedCache cache)
    {
        _environment = environment;
        _cache = cache;
    }

    // Deny-by-default: only Development and Testing may use test-support endpoints.
    private bool IsEnabled =>
        _environment.IsDevelopment() || _environment.IsEnvironment("Testing");

    // Returns the current OTP issued for an email so E2E tests can complete the
    // send-otp -> register/login flow. The read is non-consuming (it does not
    // remove the code), so the real single-use validation still applies afterwards.
    // The OTP value is never logged.
    [HttpGet("last-otp")]
    public async Task<IActionResult> GetLastOtp([FromQuery] string? email)
    {
        if (!IsEnabled)
        {
            // Behave exactly as if the route did not exist outside dev/test.
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            return BadRequest(new { message = "email query parameter is required." });
        }

        var otp = await _cache.GetStringAsync(OtpService.CacheKey(email));

        // otp is null when none has been issued (or it already expired/was used).
        return Ok(new LastOtpResponse(email, otp));
    }

    public record LastOtpResponse(string Email, string? Otp);
}
