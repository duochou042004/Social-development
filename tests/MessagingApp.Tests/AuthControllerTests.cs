using MessagingApp.Api.Controllers;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace MessagingApp.Tests;

public class AuthControllerTests
{
    private static readonly IOptions<JwtSettings> JwtOptions = Options.Create(new JwtSettings
    {
        Secret = "unit-test-secret-key-at-least-32-bytes-long!!",
        RefreshTokenExpiryDays = 7
    });

    private static AuthController CreateController(
        Mock<IOtpService> otp, Mock<IEmailSender> email, Mock<IAuthService>? auth = null)
    {
        auth ??= new Mock<IAuthService>();
        otp.Setup(o => o.TryStartSendAsync(It.IsAny<string>())).ReturnsAsync(true);
        var controller = new AuthController(
            auth.Object, otp.Object, email.Object, JwtOptions, NullLogger<AuthController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        return controller;
    }

    [Fact]
    public async Task SendOtp_DoesNotLeakOtpInResponse()
    {
        var otp = new Mock<IOtpService>();
        otp.Setup(o => o.GenerateOtpAsync(It.IsAny<string>())).ReturnsAsync("654321");
        var email = new Mock<IEmailSender>();
        email.Setup(e => e.SendOtpEmailAsync(It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(true);

        var controller = CreateController(otp, email);

        var result = await controller.SendOtp(new SendOtpRequest { Email = "User@Example.com" });

        var ok = Assert.IsType<OkObjectResult>(result);
        // The response payload must not expose the OTP under any property.
        var payloadProps = ok.Value!.GetType().GetProperties();
        Assert.DoesNotContain(payloadProps, p =>
            string.Equals(p.Name, "otp", StringComparison.OrdinalIgnoreCase));
        var serialized = System.Text.Json.JsonSerializer.Serialize(ok.Value);
        Assert.DoesNotContain("654321", serialized);
    }

    [Fact]
    public async Task SendOtp_DeliversToNormalizedEmail()
    {
        var otp = new Mock<IOtpService>();
        otp.Setup(o => o.GenerateOtpAsync(It.IsAny<string>())).ReturnsAsync("111111");
        var email = new Mock<IEmailSender>();
        email.Setup(e => e.SendOtpEmailAsync(It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(true);

        var controller = CreateController(otp, email);

        await controller.SendOtp(new SendOtpRequest { Email = "  User@Example.com  " });

        otp.Verify(o => o.GenerateOtpAsync("user@example.com"), Times.Once);
        email.Verify(e => e.SendOtpEmailAsync("user@example.com", "111111"), Times.Once);
    }

    [Fact]
    public async Task Register_SetsHttpOnlyRefreshCookie_AndOmitsTokenFromBody()
    {
        var auth = new Mock<IAuthService>();
        auth.Setup(a => a.RegisterAsync(It.IsAny<RegisterRequest>())).ReturnsAsync(new AuthResponse
        {
            AccessToken = "access-token",
            RefreshToken = "the-secret-refresh-token",
            ExpiresAt = DateTime.UtcNow.AddMinutes(60),
            User = new UserDto { Id = Guid.NewGuid(), Email = "user@example.com", DisplayName = "User" }
        });

        var controller = CreateController(new Mock<IOtpService>(), new Mock<IEmailSender>(), auth);

        var result = await controller.Register(new RegisterRequest
        {
            Email = "user@example.com",
            Otp = "123456",
            DisplayName = "User"
        });

        var ok = Assert.IsType<OkObjectResult>(result);
        var body = Assert.IsType<AuthResponse>(ok.Value);
        // Token must NOT be in the response body...
        Assert.Equal(string.Empty, body.RefreshToken);
        Assert.DoesNotContain("the-secret-refresh-token", System.Text.Json.JsonSerializer.Serialize(body));
        // ...but must be set as an HttpOnly cookie.
        var setCookie = controller.Response.Headers["Set-Cookie"].ToString();
        Assert.Contains("refreshToken=the-secret-refresh-token", setCookie);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)] // another tab has just rotated the token and set the new cookie
    public async Task RefusedRefresh_Returns401_AndClearsTheCookieUnlessSuperseded(bool superseded, bool clears)
    {
        var auth = new Mock<IAuthService>();
        auth.Setup(a => a.RefreshTokenAsync("old")).ReturnsAsync(new RefreshResult(null, superseded));
        var controller = CreateController(new Mock<IOtpService>(), new Mock<IEmailSender>(), auth);
        controller.Request.Headers.Cookie = "refreshToken=old";

        var result = await controller.RefreshToken();

        Assert.IsType<UnauthorizedObjectResult>(result);
        Assert.Equal(clears, controller.Response.Headers.ContainsKey("Set-Cookie"));
    }

    // The one-time code is used up by then, so the user could not simply try again.
    [Fact]
    public async Task Login_Succeeds_WhenTheOldSessionCannotBeRevoked()
    {
        var auth = new Mock<IAuthService>();
        auth.Setup(a => a.LoginAsync(It.IsAny<LoginRequest>()))
            .ReturnsAsync(new AuthResponse { AccessToken = "access-token", RefreshToken = "new" });
        auth.Setup(a => a.RevokeRefreshTokenAsync("old")).ThrowsAsync(new InvalidOperationException("database down"));
        var controller = CreateController(new Mock<IOtpService>(), new Mock<IEmailSender>(), auth);
        controller.Request.Headers.Cookie = "refreshToken=old";

        var result = await controller.Login(new LoginRequest { Email = "user@example.com", Otp = "123456" });

        Assert.IsType<OkObjectResult>(result);
        Assert.Contains("refreshToken=new", controller.Response.Headers.SetCookie.ToString());
        auth.Verify(a => a.RevokeRefreshTokenAsync("old"), Times.Once);
    }

    [Fact]
    public async Task SendOtp_WhenEmailDeliveryFails_Returns502()
    {
        var otp = new Mock<IOtpService>();
        otp.Setup(o => o.GenerateOtpAsync(It.IsAny<string>())).ReturnsAsync("222222");
        var email = new Mock<IEmailSender>();
        email.Setup(e => e.SendOtpEmailAsync(It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(false);

        var controller = CreateController(otp, email);

        var result = await controller.SendOtp(new SendOtpRequest { Email = "user@example.com" });

        var status = Assert.IsType<ObjectResult>(result);
        Assert.Equal(502, status.StatusCode);
        otp.Verify(o => o.InvalidateOtpAsync("user@example.com"), Times.Once);
    }
}
