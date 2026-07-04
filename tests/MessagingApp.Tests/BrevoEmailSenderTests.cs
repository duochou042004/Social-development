using MessagingApp.Api.Services;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace MessagingApp.Tests;

public class BrevoEmailSenderTests
{
    private sealed class StubHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "MessagingApp.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static BrevoEmailSender CreateSender(string apiKey, string environmentName)
    {
        var settings = Options.Create(new BrevoSettings { ApiKey = apiKey });
        var env = new StubHostEnvironment { EnvironmentName = environmentName };
        // Factory is only exercised when a key is configured; a bare mock is enough here.
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(new HttpClient());
        return new BrevoEmailSender(factory.Object, settings, env, NullLogger<BrevoEmailSender>.Instance);
    }

    [Fact]
    public async Task NoApiKey_InDevelopment_UsesDevFallbackAndSucceeds()
    {
        var sender = CreateSender(apiKey: "", environmentName: Environments.Development);

        var sent = await sender.SendOtpEmailAsync("user@example.com", "123456");

        Assert.True(sent);
    }

    [Fact]
    public async Task NoApiKey_InProduction_Fails()
    {
        var sender = CreateSender(apiKey: "", environmentName: Environments.Production);

        var sent = await sender.SendOtpEmailAsync("user@example.com", "123456");

        Assert.False(sent);
    }

    [Fact]
    public async Task Notification_NoApiKey_InDevelopment_UsesDevFallback()
    {
        var sender = CreateSender(apiKey: "", environmentName: Environments.Development);

        var sent = await sender.SendNotificationEmailAsync("user@example.com", "New message", "Hi there");

        Assert.True(sent);
    }

    [Fact]
    public async Task Notification_NoApiKey_InProduction_Fails()
    {
        var sender = CreateSender(apiKey: "", environmentName: Environments.Production);

        var sent = await sender.SendNotificationEmailAsync("user@example.com", "New message", "Hi there");

        Assert.False(sent);
    }
}
