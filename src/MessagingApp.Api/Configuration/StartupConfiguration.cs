using System.Net;
using System.Net.Mail;
using System.Text;
using MessagingApp.Api.Services;
using Microsoft.AspNetCore.HttpOverrides;
using IPNetwork = System.Net.IPNetwork;

namespace MessagingApp.Api.Configuration;

public sealed class DeploymentSettings
{
    public const string SectionName = "Deployment";
    public const string DefaultPublicBaseUrl = "http://localhost:5071";

    public string PublicBaseUrl { get; set; } = DefaultPublicBaseUrl;
    public string CorsAllowedOrigins { get; set; } = string.Empty;

    // Reverse proxies whose X-Forwarded-For and X-Forwarded-Proto are trusted: IP addresses or CIDR networks.
    public string TrustedProxies { get; set; } = string.Empty;

    public string[] GetCorsAllowedOrigins() => SplitList(CorsAllowedOrigins);

    public string[] GetTrustedProxies() => SplitList(TrustedProxies);

    // The client is the last address in the chain that is not a trusted proxy.
    public ForwardedHeadersOptions CreateForwardedHeadersOptions()
    {
        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            ForwardLimit = null,
        };
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();
        foreach (var entry in GetTrustedProxies())
        {
            if (entry.Contains('/'))
            {
                options.KnownIPNetworks.Add(IPNetwork.Parse(entry));
            }
            else
            {
                options.KnownProxies.Add(IPAddress.Parse(entry));
            }
        }

        return options;
    }

    private static string[] SplitList(string? value)
        => (value ?? string.Empty).Split(
            ';',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

public sealed record StartupConfiguration(
    DeploymentSettings Deployment,
    MediaStorageSettings MediaStorage,
    MalwareScanningSettings MalwareScanning,
    JwtSettings Jwt,
    BrevoSettings Brevo,
    WebPushSettings WebPush,
    string? SqlServerConnection,
    string? MongoDbConnection,
    string? MongoDatabaseName,
    string? MongoMessagesCollectionName,
    string? AllowedHosts);

public static class StartupConfigurationValidator
{
    private const string InsecureDevelopmentJwtSecret =
        "YourSuperSecretKeyForJwtTokenGeneration123456789";

    public static IReadOnlyList<string> GetErrors(
        StartupConfiguration configuration,
        bool isProduction)
    {
        var errors = new List<string>();

        var publicBaseUrl = ValidateOrigin(
            configuration.Deployment.PublicBaseUrl,
            "Deployment:PublicBaseUrl",
            errors);

        errors.AddRange(MediaStorageSettingsValidator.GetErrors(
            configuration.MediaStorage,
            isProduction));
        errors.AddRange(MalwareScanningSettingsValidator.GetErrors(
            configuration.MalwareScanning,
            isProduction));
        errors.AddRange(WebPushSettingsValidator.GetErrors(
            configuration.WebPush,
            isProduction));

        var allowedOrigins = configuration.Deployment.GetCorsAllowedOrigins();
        if (allowedOrigins.Length == 0)
        {
            errors.Add("Deployment:CorsAllowedOrigins must contain at least one web origin.");
        }
        else
        {
            var normalizedOrigins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var index = 0; index < allowedOrigins.Length; index++)
            {
                var key = $"Deployment:CorsAllowedOrigins[{index}]";
                var origin = ValidateOrigin(allowedOrigins[index], key, errors);
                if (origin != null
                    && !normalizedOrigins.Add(origin.GetLeftPart(UriPartial.Authority)))
                {
                    errors.Add($"{key} duplicates another configured origin.");
                }

                if (isProduction && origin != null)
                {
                    if (!origin.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                    {
                        errors.Add($"{key} must use HTTPS in Production.");
                    }

                    if (origin.IsLoopback)
                    {
                        errors.Add($"{key} cannot be a loopback origin in Production.");
                    }
                }
            }
        }

        foreach (var entry in configuration.Deployment.GetTrustedProxies())
        {
            if (!IsValidTrustedProxy(entry))
            {
                errors.Add($"Deployment:TrustedProxies entry '{entry}' must be a complete IP address or a CIDR network of at least /8 (IPv4) or /7 (IPv6).");
            }
        }

        if (!isProduction)
        {
            return errors;
        }

        if (publicBaseUrl != null)
        {
            if (!publicBaseUrl.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add("Deployment:PublicBaseUrl must use HTTPS in Production.");
            }

            if (publicBaseUrl.IsLoopback)
            {
                errors.Add("Deployment:PublicBaseUrl cannot use a loopback host in Production.");
            }
        }

        ValidateProductionJwt(configuration.Jwt, errors);
        ValidateProductionEmail(configuration.Brevo, errors);
        ValidateProductionConnectionString(
            configuration.SqlServerConnection,
            "ConnectionStrings:SqlServerConnection",
            errors);
        ValidateProductionConnectionString(
            configuration.MongoDbConnection,
            "ConnectionStrings:MongoDbConnection",
            errors);
        ValidateRequiredValue(
            configuration.MongoDatabaseName,
            "MongoDbSettings:DatabaseName",
            errors);
        ValidateRequiredValue(
            configuration.MongoMessagesCollectionName,
            "MongoDbSettings:MessagesCollectionName",
            errors);

        if (string.IsNullOrWhiteSpace(configuration.AllowedHosts)
            || configuration.AllowedHosts
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(host => host == "*"))
        {
            errors.Add("AllowedHosts must list the API host names explicitly in Production.");
        }

        return errors;
    }

    public static void ThrowIfInvalid(
        StartupConfiguration configuration,
        bool isProduction)
    {
        var errors = GetErrors(configuration, isProduction);
        if (errors.Count == 0)
        {
            return;
        }

        throw new InvalidOperationException(
            "Invalid startup configuration:"
            + Environment.NewLine
            + string.Join(Environment.NewLine, errors.Select(error => $"- {error}")));
    }

    // Very large networks would let clients choose their own address. The parsers also accept
    // short IPv4 forms such as "10.0.0", which are more likely a typing error.
    private static bool IsValidTrustedProxy(string entry)
    {
        var isIPv6 = entry.Contains(':');
        if (!isIPv6 && entry.Count(c => c == '.') != 3)
        {
            return false;
        }

        return entry.Contains('/')
            ? IPNetwork.TryParse(entry, out var network) && network.PrefixLength >= (isIPv6 ? 7 : 8)
            : IPAddress.TryParse(entry, out _);
    }

    private static Uri? ValidateOrigin(string? value, string key, ICollection<string> errors)
    {
        var trimmed = value?.Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(trimmed)
            || !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment)
            || uri.AbsolutePath != "/")
        {
            errors.Add($"{key} must be an exact HTTP or HTTPS origin without a path, query, credentials, or wildcard.");
            return null;
        }

        return uri;
    }

    private static void ValidateProductionJwt(JwtSettings settings, ICollection<string> errors)
    {
        if (string.IsNullOrWhiteSpace(settings.Secret)
            || settings.Secret == InsecureDevelopmentJwtSecret
            || LooksLikePlaceholder(settings.Secret)
            || Encoding.UTF8.GetByteCount(settings.Secret) < 32)
        {
            errors.Add(
                "JwtSettings:Secret must be a non-placeholder secret of at least 32 bytes in Production.");
        }

        if (string.IsNullOrWhiteSpace(settings.Issuer))
        {
            errors.Add("JwtSettings:Issuer is required in Production.");
        }

        if (string.IsNullOrWhiteSpace(settings.Audience))
        {
            errors.Add("JwtSettings:Audience is required in Production.");
        }

        if (settings.ExpiryMinutes <= 0)
        {
            errors.Add("JwtSettings:ExpiryMinutes must be greater than zero.");
        }

        if (settings.RefreshTokenExpiryDays <= 0)
        {
            errors.Add("JwtSettings:RefreshTokenExpiryDays must be greater than zero.");
        }
    }

    private static void ValidateProductionEmail(
        BrevoSettings settings,
        ICollection<string> errors)
    {
        if (string.IsNullOrWhiteSpace(settings.ApiKey)
            || LooksLikePlaceholder(settings.ApiKey))
        {
            errors.Add("BrevoSettings:ApiKey must be configured in Production.");
        }

        if (!MailAddress.TryCreate(settings.SenderEmail, out _)
            || LooksLikePlaceholder(settings.SenderEmail)
            || settings.SenderEmail.Equals(
                "no-reply@example.com",
                StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(
                "BrevoSettings:SenderEmail must be a valid, verified, non-placeholder address in Production.");
        }

        if (string.IsNullOrWhiteSpace(settings.SenderName))
        {
            errors.Add("BrevoSettings:SenderName is required in Production.");
        }
    }

    private static void ValidateProductionConnectionString(
        string? connectionString,
        string key,
        ICollection<string> errors)
    {
        if (string.IsNullOrWhiteSpace(connectionString)
            || LooksLikePlaceholder(connectionString)
            || connectionString.Contains("YourStrong@Password123", StringComparison.OrdinalIgnoreCase)
            || connectionString.Contains("YourStrong%40Password123", StringComparison.OrdinalIgnoreCase))
        {
            errors.Add($"{key} must be replaced with a non-development value in Production.");
        }
    }

    private static void ValidateRequiredValue(
        string? value,
        string key,
        ICollection<string> errors)
    {
        if (string.IsNullOrWhiteSpace(value) || LooksLikePlaceholder(value))
        {
            errors.Add($"{key} is required in Production.");
        }
    }

    private static bool LooksLikePlaceholder(string value)
        => value.Contains("REPLACE_WITH", StringComparison.OrdinalIgnoreCase)
            || value.Contains("YOUR_", StringComparison.OrdinalIgnoreCase)
            || value.Contains("YOUR-", StringComparison.OrdinalIgnoreCase);
}
