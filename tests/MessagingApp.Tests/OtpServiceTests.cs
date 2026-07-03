using MessagingApp.Api.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MessagingApp.Tests;

public class OtpServiceTests
{
    private static OtpService CreateService() => new(new FakeDistributedCache(), NullLogger<OtpService>.Instance);

    [Fact]
    public async Task Generate_Then_Validate_Succeeds()
    {
        var service = CreateService();
        const string email = "user@example.com";

        var otp = await service.GenerateOtpAsync(email);

        Assert.Matches("^[0-9]{6}$", otp);
        Assert.True(await service.ValidateOtpAsync(email, otp));
    }

    [Fact]
    public async Task Validate_WrongCode_Fails()
    {
        var service = CreateService();
        const string email = "user@example.com";
        await service.GenerateOtpAsync(email);

        Assert.False(await service.ValidateOtpAsync(email, "000000"));
    }

    [Fact]
    public async Task Otp_IsSingleUse()
    {
        var service = CreateService();
        const string email = "user@example.com";
        var otp = await service.GenerateOtpAsync(email);

        Assert.True(await service.ValidateOtpAsync(email, otp));
        // A replay of the same code must fail.
        Assert.False(await service.ValidateOtpAsync(email, otp));
    }

    [Fact]
    public async Task Validate_UnknownIdentifier_Fails()
    {
        var service = CreateService();
        Assert.False(await service.ValidateOtpAsync("nobody@example.com", "123456"));
    }

    [Fact]
    public async Task Identifier_IsCaseInsensitive()
    {
        var service = CreateService();
        var otp = await service.GenerateOtpAsync("User@Example.com");

        Assert.True(await service.ValidateOtpAsync("user@example.com", otp));
    }
}
