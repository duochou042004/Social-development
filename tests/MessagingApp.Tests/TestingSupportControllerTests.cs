using MessagingApp.Api.Controllers;
using MessagingApp.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace MessagingApp.Tests;

public class TestingSupportControllerTests
{
    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public FakeHostEnvironment(string environmentName) => EnvironmentName = environmentName;
        public string EnvironmentName { get; set; }
        public string ApplicationName { get; set; } = "MessagingApp.Api";
        public string ContentRootPath { get; set; } = "/";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static TestingSupportController CreateController(string environment, IDistributedCache cache)
        => new(new FakeHostEnvironment(environment), cache);

    private static async Task<IDistributedCache> CacheWithOtp(string email, string otp)
    {
        var cache = new FakeDistributedCache();
        await cache.SetStringAsync(OtpService.CacheKey(email), otp);
        return cache;
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    [InlineData("QA")]
    public async Task GetLastOtp_OutsideDevOrTesting_Returns404(string environment)
    {
        var cache = await CacheWithOtp("user@example.com", "123456");
        var controller = CreateController(environment, cache);

        var result = await controller.GetLastOtp("user@example.com");

        // Must be indistinguishable from a non-existent route in deployed envs.
        Assert.IsType<NotFoundResult>(result);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    public async Task GetLastOtp_InDevOrTesting_ReturnsIssuedOtp(string environment)
    {
        const string email = "user@example.com";
        var cache = await CacheWithOtp(email, "654321");
        var controller = CreateController(environment, cache);

        var result = await controller.GetLastOtp(email);

        var ok = Assert.IsType<OkObjectResult>(result);
        var payload = Assert.IsType<TestingSupportController.LastOtpResponse>(ok.Value);
        Assert.Equal(email, payload.Email);
        Assert.Equal("654321", payload.Otp);
    }

    [Fact]
    public async Task GetLastOtp_NormalizesEmailLikeOtpService()
    {
        // OtpService stores under the trimmed/lowercased identifier; a differently
        // cased/spaced lookup must still resolve to the same code.
        var cache = await CacheWithOtp("user@example.com", "111222");
        var controller = CreateController("Testing", cache);

        var result = await controller.GetLastOtp("  User@Example.COM  ");

        var ok = Assert.IsType<OkObjectResult>(result);
        var payload = Assert.IsType<TestingSupportController.LastOtpResponse>(ok.Value);
        Assert.Equal("111222", payload.Otp);
    }

    [Fact]
    public async Task GetLastOtp_NoOtpIssued_ReturnsOkWithNullOtp()
    {
        var controller = CreateController("Testing", new FakeDistributedCache());

        var result = await controller.GetLastOtp("nobody@example.com");

        var ok = Assert.IsType<OkObjectResult>(result);
        var payload = Assert.IsType<TestingSupportController.LastOtpResponse>(ok.Value);
        Assert.Null(payload.Otp);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetLastOtp_BlankEmail_ReturnsBadRequest(string? email)
    {
        var controller = CreateController("Testing", new FakeDistributedCache());

        var result = await controller.GetLastOtp(email);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task GetLastOtp_DoesNotConsumeTheOtp()
    {
        const string email = "peek@example.com";
        var cache = await CacheWithOtp(email, "909090");
        var controller = CreateController("Testing", cache);

        await controller.GetLastOtp(email);

        // The code must still be present after a read (non-consuming peek).
        Assert.Equal("909090", await cache.GetStringAsync(OtpService.CacheKey(email)));
    }
}
