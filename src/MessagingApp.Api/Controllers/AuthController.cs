using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MessagingApp.Api.Services;
using MessagingApp.Api.DTOs;

namespace MessagingApp.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private const string RefreshTokenCookie = "refreshToken";

    private readonly IAuthService _authService;
    private readonly IOtpService _otpService;
    private readonly IEmailSender _emailSender;
    private readonly JwtSettings _jwtSettings;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        IAuthService authService,
        IOtpService otpService,
        IEmailSender emailSender,
        IOptions<JwtSettings> jwtSettings,
        ILogger<AuthController> logger)
    {
        _authService = authService;
        _otpService = otpService;
        _emailSender = emailSender;
        _jwtSettings = jwtSettings.Value;
        _logger = logger;
    }

    [HttpPost("send-otp")]
    public async Task<IActionResult> SendOtp([FromBody] SendOtpRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var email = request.Email.Trim().ToLowerInvariant();

        try
        {
            if (!await _otpService.TryStartSendAsync(email))
            {
                // The client can go on with the earlier code while that code is usable.
                return await _otpService.HasActiveOtpAsync(email)
                    ? Ok(new { message = "An OTP was sent recently. Please check your email." })
                    : StatusCode(429, new { message = "Please wait a minute before requesting a new OTP." });
            }

            var otp = await _otpService.GenerateOtpAsync(email);
            var sent = false;
            try
            {
                sent = await _emailSender.SendOtpEmailAsync(email, otp);
            }
            finally
            {
                if (!sent)
                {
                    // Also when the sender throws. Keep the cooldown: otherwise a failing
                    // provider would allow unlimited new budgets.
                    await _otpService.InvalidateOtpAsync(email);
                }
            }

            if (!sent)
            {
                return StatusCode(502, new { message = "Failed to deliver OTP email. Please try again later." });
            }

            // The OTP is delivered only by email; it is never returned in the response.
            return Ok(new { message = "OTP sent successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending OTP");
            return StatusCode(500, new { message = "Failed to send OTP" });
        }
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            var result = await _authService.RegisterAsync(request);

            if (result == null)
            {
                return BadRequest(new { message = "Registration failed. Invalid OTP or user already exists." });
            }

            await RevokeReplacedSessionAsync();
            return Ok(IssueRefreshCookie(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during registration");
            return StatusCode(500, new { message = "Registration failed" });
        }
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            var result = await _authService.LoginAsync(request);

            if (result == null)
            {
                return Unauthorized(new { message = "Login failed. Invalid OTP or user not found." });
            }

            await RevokeReplacedSessionAsync();
            return Ok(IssueRefreshCookie(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during login");
            return StatusCode(500, new { message = "Login failed" });
        }
    }

    [HttpPost("refresh-token")]
    public async Task<IActionResult> RefreshToken()
    {
        // The refresh token is transported only as an HttpOnly cookie, so it is
        // never exposed to JavaScript (mitigates XSS token theft).
        var refreshToken = Request.Cookies[RefreshTokenCookie];
        if (string.IsNullOrEmpty(refreshToken))
        {
            return Unauthorized(new { message = "Missing refresh token" });
        }

        try
        {
            var result = await _authService.RefreshTokenAsync(refreshToken);

            if (result.Response == null)
            {
                // Clearing would delete the cookie that the other request has just set.
                if (!result.Superseded)
                {
                    ClearRefreshCookie();
                }

                return Unauthorized(new { message = "Invalid or expired refresh token" });
            }

            return Ok(IssueRefreshCookie(result.Response));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error refreshing token");
            return StatusCode(500, new { message = "Token refresh failed" });
        }
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        try
        {
            var refreshToken = Request.Cookies[RefreshTokenCookie];
            if (!string.IsNullOrEmpty(refreshToken))
            {
                await _authService.RevokeRefreshTokenAsync(refreshToken);
            }

            ClearRefreshCookie();
            return Ok(new { message = "Logged out successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during logout");
            return StatusCode(500, new { message = "Logout failed" });
        }
    }

    // The new cookie overwrites the old one, so nobody would sign the old session out, or notice
    // that a thief still uses it.
    private async Task RevokeReplacedSessionAsync()
    {
        var oldToken = Request.Cookies[RefreshTokenCookie];
        if (string.IsNullOrEmpty(oldToken))
        {
            return;
        }

        try
        {
            await _authService.RevokeRefreshTokenAsync(oldToken);
        }
        catch (Exception ex)
        {
            // The one-time code is already used, so the sign-in must not fail here.
            _logger.LogError(ex, "Could not revoke the session replaced by a new sign-in");
        }
    }

    // Sets the refresh token as an HttpOnly cookie and removes it from the JSON
    // body so the SPA only ever holds the short-lived access token.
    private AuthResponse IssueRefreshCookie(AuthResponse response)
    {
        var secure = Request.IsHttps;
        Response.Cookies.Append(RefreshTokenCookie, response.RefreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            // Cross-site cookies require SameSite=None + Secure; over plain HTTP
            // (local dev) fall back to Lax, which is valid for same-site requests.
            SameSite = secure ? SameSiteMode.None : SameSiteMode.Lax,
            Expires = DateTimeOffset.UtcNow.AddDays(_jwtSettings.RefreshTokenExpiryDays),
            Path = "/",
            IsEssential = true
        });

        response.RefreshToken = string.Empty;
        return response;
    }

    private void ClearRefreshCookie()
    {
        var secure = Request.IsHttps;
        Response.Cookies.Append(RefreshTokenCookie, string.Empty, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = secure ? SameSiteMode.None : SameSiteMode.Lax,
            Expires = DateTimeOffset.UtcNow.AddDays(-1),
            Path = "/",
            IsEssential = true
        });
    }
}
