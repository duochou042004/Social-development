using MessagingApp.Api.Controllers;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace MessagingApp.Tests;

public class AuthControllerTests
{
    private static AuthController CreateController(
        Mock<IOtpService> otp, Mock<IEmailSender> email)
    {
        var auth = new Mock<IAuthService>();
        return new AuthController(auth.Object, otp.Object, email.Object, NullLogger<AuthController>.Instance);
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
    }
}
