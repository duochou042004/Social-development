using System.Security.Cryptography;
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
            new MediaStorageSettings
            {
                Provider = MediaStorageSettings.FileSystemProvider,
            },
            new MalwareScanningSettings
            {
                Enabled = false,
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
            new WebPushSettings(),
            "Server=localhost;Password=YourStrong@Password123;",
            "mongodb://admin:YourStrong%40Password123@localhost:27017/messaging",
            null,
            null,
            "*");

        var errors = StartupConfigurationValidator.GetErrors(configuration, isProduction: true);

        Assert.Contains(errors, error => error.Contains("Deployment:PublicBaseUrl"));
        Assert.Contains(errors, error => error.Contains("Deployment:CorsAllowedOrigins"));
        Assert.Contains(errors, error => error.Contains("MediaStorage:Provider"));
        Assert.Contains(errors, error => error.Contains("MalwareScanning:Enabled"));
        Assert.Contains(errors, error => error.Contains("JwtSettings:Secret"));
        Assert.Contains(errors, error => error.Contains("BrevoSettings:ApiKey"));
        Assert.Contains(errors, error => error.Contains("BrevoSettings:SenderEmail"));
        Assert.Contains(errors, error => error.Contains("WebPush:Subject"));
        Assert.Contains(errors, error => error.Contains("ConnectionStrings:SqlServerConnection"));
        Assert.Contains(errors, error => error.Contains("ConnectionStrings:MongoDbConnection"));
        Assert.Contains(errors, error => error.Contains("MongoDbSettings:DatabaseName"));
        Assert.Contains(errors, error => error.Contains("MongoDbSettings:MessagesCollectionName"));
        Assert.Contains(errors, error => error.Contains("AllowedHosts"));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("10.0.0.0/8; 192.0.2.1;2001:db8::/32 ; ::1;fd00::/7", true)]
    [InlineData("proxy.internal", false)]
    [InlineData("10.0.0.0/33", false)]
    [InlineData("0.0.0.0/0", false)]
    [InlineData("0.0.0.0/1;128.0.0.0/1", false)]
    [InlineData("10.0.0", false)]
    [InlineData("10", false)]
    [InlineData("10.0.0.0/8;::/0", false)]
    public void TrustedProxies_MustBeAddressesOrNetworks(string trustedProxies, bool valid)
    {
        var configuration = CreateValidProductionConfiguration();
        configuration.Deployment.TrustedProxies = trustedProxies;

        var errors = StartupConfigurationValidator.GetErrors(configuration, isProduction: true);

        Assert.Equal(valid, !errors.Any(error => error.Contains("Deployment:TrustedProxies")));
        if (valid)
        {
            var options = configuration.Deployment.CreateForwardedHeadersOptions();
            Assert.Equal(
                configuration.Deployment.GetTrustedProxies().Length,
                options.KnownProxies.Count + options.KnownIPNetworks.Count);
        }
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

    [Fact]
    public void Production_RejectsAutoCreatedOrInsecureS3Storage()
    {
        var configuration = CreateValidProductionConfiguration();
        configuration.MediaStorage.ServiceUrl = "http://objects.example.test";
        configuration.MediaStorage.AutoCreateBucket = true;

        var errors = StartupConfigurationValidator.GetErrors(
            configuration,
            isProduction: true);

        Assert.Contains(
            errors,
            error => error.Contains("MediaStorage:ServiceUrl"));
        Assert.Contains(
            errors,
            error => error.Contains("MediaStorage:AutoCreateBucket"));
    }

    [Fact]
    public void S3Storage_RequiresCredentialPairAndValidBucket()
    {
        var configuration = CreateValidProductionConfiguration();
        configuration.MediaStorage.BucketName = "INVALID_BUCKET";
        configuration.MediaStorage.AccessKey = "access-only";
        configuration.MediaStorage.SecretKey = "";

        var errors = StartupConfigurationValidator.GetErrors(
            configuration,
            isProduction: false);

        Assert.Contains(
            errors,
            error => error.Contains("MediaStorage:BucketName"));
        Assert.Contains(
            errors,
            error => error.Contains("MediaStorage:AccessKey"));
    }

    [Fact]
    public void Production_RejectsLoopbackStorageAndPlaceholderCredentials()
    {
        var configuration = CreateValidProductionConfiguration();
        configuration.MediaStorage.ServiceUrl = "https://localhost:9000";
        configuration.MediaStorage.AccessKey = "YOUR_MEDIA_ACCESS_KEY";
        configuration.MediaStorage.SecretKey = "ChangeThisSecret";

        var errors = StartupConfigurationValidator.GetErrors(
            configuration,
            isProduction: true);

        Assert.Contains(
            errors,
            error => error.Contains("loopback"));
        Assert.Contains(
            errors,
            error => error.Contains("placeholder"));
    }

    [Fact]
    public void Production_RequiresMalwareScanning()
    {
        var configuration = CreateValidProductionConfiguration();
        configuration.MalwareScanning.Enabled = false;

        var errors = StartupConfigurationValidator.GetErrors(
            configuration,
            isProduction: true);

        Assert.Contains(
            errors,
            error => error.Contains("MalwareScanning:Enabled"));
    }

    [Fact]
    public void Production_RequiresCompleteWebPushConfiguration()
    {
        var configuration = CreateValidProductionConfiguration();
        configuration.WebPush.PrivateKey = "";

        var errors = StartupConfigurationValidator.GetErrors(
            configuration,
            isProduction: true);

        Assert.Contains(
            errors,
            error => error.Contains(
                "WebPush:Subject, WebPush:PublicKey, and WebPush:PrivateKey"));
        Assert.Contains(
            errors,
            error => error.Contains("WebPush:PrivateKey"));
    }

    [Fact]
    public void WebPush_RejectsMismatchedVapidKeyPair()
    {
        var configuration = CreateValidProductionConfiguration();
        configuration.WebPush.PrivateKey =
            CreateValidWebPushSettings().PrivateKey;

        var errors = StartupConfigurationValidator.GetErrors(
            configuration,
            isProduction: true);

        Assert.Contains(
            errors,
            error => error.Contains("matching valid P-256 key pair"));
    }

    [Fact]
    public void Development_AllowsWebPushToBeDisabledButRejectsPartialKeys()
    {
        var configuration = CreateValidProductionConfiguration();
        configuration.WebPush.Subject = "";
        configuration.WebPush.PublicKey = "";
        configuration.WebPush.PrivateKey = "";

        Assert.DoesNotContain(
            StartupConfigurationValidator.GetErrors(
                configuration,
                isProduction: false),
            error => error.Contains("WebPush:"));

        configuration.WebPush.Subject = "mailto:operator@example.test";
        var errors = StartupConfigurationValidator.GetErrors(
            configuration,
            isProduction: false);

        Assert.Contains(
            errors,
            error => error.Contains(
                "WebPush:Subject, WebPush:PublicKey, and WebPush:PrivateKey"));
    }

    [Fact]
    public void EnabledMalwareScanning_RequiresValidConnectionAndUploadLimit()
    {
        var configuration = CreateValidProductionConfiguration();
        configuration.MalwareScanning.Host = "https://clamav.example.test/path";
        configuration.MalwareScanning.Port = 0;
        configuration.MalwareScanning.ConnectTimeoutSeconds = 0;
        configuration.MalwareScanning.ScanTimeoutSeconds = 0;
        configuration.MalwareScanning.MaxStreamSizeBytes = 25 * 1024 * 1024;

        var errors = StartupConfigurationValidator.GetErrors(
            configuration,
            isProduction: false);

        Assert.Contains(errors, error => error.Contains("MalwareScanning:Host"));
        Assert.Contains(errors, error => error.Contains("MalwareScanning:Port"));
        Assert.Contains(
            errors,
            error => error.Contains("MalwareScanning:ConnectTimeoutSeconds"));
        Assert.Contains(
            errors,
            error => error.Contains("MalwareScanning:ScanTimeoutSeconds"));
        Assert.Contains(
            errors,
            error => error.Contains("MalwareScanning:MaxStreamSizeBytes"));
    }

    [Theory]
    [InlineData("YOUR_PRIVATE_CLAMAV_HOST")]
    [InlineData("https://clamav.example.test")]
    [InlineData("clamav.internal/path")]
    public void EnabledMalwareScanning_RejectsInvalidOrPlaceholderHost(
        string host)
    {
        var configuration = CreateValidProductionConfiguration();
        configuration.MalwareScanning.Host = host;

        var errors = StartupConfigurationValidator.GetErrors(
            configuration,
            isProduction: false);

        Assert.Contains(
            errors,
            error => error.Contains("MalwareScanning:Host"));
    }

    private static StartupConfiguration CreateValidProductionConfiguration()
        => new(
            new DeploymentSettings
            {
                PublicBaseUrl = "https://api.example.test",
                CorsAllowedOrigins = "https://chat.example.test",
            },
            new MediaStorageSettings
            {
                Provider = MediaStorageSettings.S3Provider,
                Region = "us-east-1",
                BucketName = "messaging-production-media",
                ServiceUrl = "https://objects.example.test",
                AutoCreateBucket = false,
            },
            new MalwareScanningSettings
            {
                Enabled = true,
                Host = "clamav.internal",
                Port = 3310,
                ConnectTimeoutSeconds = 5,
                ScanTimeoutSeconds = 120,
                MaxStreamSizeBytes =
                    MalwareScanningSettings.MinimumStreamSizeBytes,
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
            CreateValidWebPushSettings(),
            "Server=sql.example.test;Database=MessagingDb;User Id=app;Password=secret;",
            "mongodb://app:secret@mongo.example.test:27017/messaging",
            "messaging",
            "messages",
            "api.example.test");

    private static WebPushSettings CreateValidWebPushSettings()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var parameters = key.ExportParameters(includePrivateParameters: true);
        var publicKey = new byte[65];
        publicKey[0] = 4;
        parameters.Q.X!.CopyTo(publicKey, 1);
        parameters.Q.Y!.CopyTo(publicKey, 33);
        return new WebPushSettings
        {
            Subject = "mailto:operator@example.test",
            PublicKey = ToBase64Url(publicKey),
            PrivateKey = ToBase64Url(parameters.D!),
            TimeToLiveSeconds = 3600,
        };
    }

    private static string ToBase64Url(byte[] bytes)
        => Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
