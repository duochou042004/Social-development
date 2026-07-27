using MessagingApp.Api.Configuration;
using MessagingApp.Api.Services;
using Xunit;

namespace MessagingApp.Tests;

public class StartupConfigurationValidatorTests
{
    private const string DevelopmentJwtSecret =
        "YourSuperSecretKeyForJwtTokenGeneration123456789";

    [Fact]
    public void ValidProductionConfiguration_HasNoErrors()
    {
        var configuration = CreateValidProductionConfiguration();

        var errors = StartupConfigurationValidator.GetErrors(configuration, isProduction: true);

        Assert.Empty(errors);
    }

    [Fact]
    public void Production_RejectsDevelopmentAndPlaceholderValues()
    {
        var configuration = new StartupConfiguration(
            new DeploymentSettings
            {
                PublicBaseUrl = "http://localhost:5071",
                CorsAllowedOrigins = "http://localhost:5173",
            },
            new JwtSettings
            {
                Secret = DevelopmentJwtSecret,
                Issuer = "MessagingApp",
                Audience = "MessagingAppUsers",
                ExpiryMinutes = 60,
                RefreshTokenExpiryDays = 7,
            },
            new BrevoSettings
            {
                ApiKey = "YOUR_BREVO_API_KEY",
                SenderEmail = "your-verified-sender@example.com",
            },
            "Server=localhost;Password=YourStrong@Password123;",
            "mongodb://admin:YourStrong%40Password123@localhost:27017/messaging",
            null,
            null,
            "*");

        var errors = StartupConfigurationValidator.GetErrors(configuration, isProduction: true);

        Assert.Contains(errors, error => error.Contains("Deployment:PublicBaseUrl"));
        Assert.Contains(errors, error => error.Contains("Deployment:CorsAllowedOrigins"));
        Assert.Contains(errors, error => error.Contains("JwtSettings:Secret"));
        Assert.Contains(errors, error => error.Contains("BrevoSettings:ApiKey"));
        Assert.Contains(errors, error => error.Contains("BrevoSettings:SenderEmail"));
        Assert.Contains(errors, error => error.Contains("ConnectionStrings:SqlServerConnection"));
        Assert.Contains(errors, error => error.Contains("ConnectionStrings:MongoDbConnection"));
        Assert.Contains(errors, error => error.Contains("MongoDbSettings:DatabaseName"));
        Assert.Contains(errors, error => error.Contains("MongoDbSettings:MessagesCollectionName"));
        Assert.Contains(errors, error => error.Contains("AllowedHosts"));
    }

    [Fact]
    public void Production_RequiresHttpsOrigins()
    {
        var configuration = CreateValidProductionConfiguration();
        configuration.Deployment.PublicBaseUrl = "http://api.example.test";
        configuration.Deployment.CorsAllowedOrigins = "http://chat.example.test";

        var errors = StartupConfigurationValidator.GetErrors(configuration, isProduction: true);

        Assert.Contains(errors, error => error.Contains("Deployment:PublicBaseUrl"));
        Assert.Contains(errors, error => error.Contains("Deployment:CorsAllowedOrigins[0]"));
    }

    [Theory]
    [InlineData("not-a-url")]
    [InlineData("https://api.example.test/path")]
    [InlineData("https://user:password@api.example.test")]
    [InlineData("ftp://api.example.test")]
    public void PublicBaseUrl_MustBeAnHttpOrigin(string value)
    {
        var configuration = CreateValidProductionConfiguration();
        configuration.Deployment.PublicBaseUrl = value;

        var errors = StartupConfigurationValidator.GetErrors(configuration, isProduction: false);

        Assert.Contains(errors, error => error.Contains("Deployment:PublicBaseUrl"));
    }

    [Theory]
    [InlineData("*")]
    [InlineData("https://chat.example.test/path")]
    [InlineData("https://chat.example.test?tenant=one")]
    public void CorsAllowedOrigins_MustContainExactOrigins(string value)
    {
        var configuration = CreateValidProductionConfiguration();
        configuration.Deployment.CorsAllowedOrigins = value;

        var errors = StartupConfigurationValidator.GetErrors(configuration, isProduction: false);

        Assert.Contains(errors, error => error.Contains("Deployment:CorsAllowedOrigins[0]"));
    }

    private static StartupConfiguration CreateValidProductionConfiguration()
        => new(
            new DeploymentSettings
            {
                PublicBaseUrl = "https://api.example.test",
                CorsAllowedOrigins = "https://chat.example.test",
            },
            new JwtSettings
            {
                Secret = "a-production-secret-that-is-longer-than-thirty-two-bytes",
                Issuer = "MessagingApp",
                Audience = "MessagingAppUsers",
                ExpiryMinutes = 60,
                RefreshTokenExpiryDays = 7,
            },
            new BrevoSettings
            {
                ApiKey = "xkeysib-production-key",
                SenderEmail = "no-reply@example.test",
                SenderName = "ChatApp",
            },
            "Server=sql.example.test;Database=MessagingDb;User Id=app;Password=secret;",
            "mongodb://app:secret@mongo.example.test:27017/messaging",
            "messaging",
            "messages",
            "api.example.test");
}
