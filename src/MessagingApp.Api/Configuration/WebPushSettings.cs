using System.Net.Mail;
using System.Security.Cryptography;

namespace MessagingApp.Api.Configuration;

public sealed class WebPushSettings
{
    public const string SectionName = "WebPush";

    public string Subject { get; set; } = string.Empty;
    public string PublicKey { get; set; } = string.Empty;
    public string PrivateKey { get; set; } = string.Empty;
    public int TimeToLiveSeconds { get; set; } = 3600;
    public string AllowedEndpointHosts { get; set; } =
        "fcm.googleapis.com;updates.push.services.mozilla.com;web.push.apple.com";

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Subject)
        && !string.IsNullOrWhiteSpace(PublicKey)
        && !string.IsNullOrWhiteSpace(PrivateKey);

    public bool IsEndpointAllowed(Uri endpoint)
    {
        if (!endpoint.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || !string.IsNullOrEmpty(endpoint.UserInfo)
            || endpoint.IsLoopback)
        {
            return false;
        }

        return GetAllowedEndpointHosts().Any(pattern =>
            pattern.StartsWith("*.", StringComparison.Ordinal)
                ? endpoint.Host.EndsWith(
                    pattern[1..],
                    StringComparison.OrdinalIgnoreCase)
                : endpoint.Host.Equals(
                    pattern,
                    StringComparison.OrdinalIgnoreCase));
    }

    public string[] GetAllowedEndpointHosts()
        => (AllowedEndpointHosts ?? string.Empty).Split(
            ';',
            StringSplitOptions.RemoveEmptyEntries
            | StringSplitOptions.TrimEntries);
}

public static class WebPushSettingsValidator
{
    public static IReadOnlyList<string> GetErrors(
        WebPushSettings settings,
        bool isProduction)
    {
        var errors = new List<string>();
        var hasAnyKey = !string.IsNullOrWhiteSpace(settings.Subject)
            || !string.IsNullOrWhiteSpace(settings.PublicKey)
            || !string.IsNullOrWhiteSpace(settings.PrivateKey);

        if (!hasAnyKey && !isProduction)
        {
            return errors;
        }

        if (!settings.IsConfigured)
        {
            errors.Add(
                "WebPush:Subject, WebPush:PublicKey, and WebPush:PrivateKey must be configured together.");
        }

        if (!IsValidSubject(settings.Subject))
        {
            errors.Add(
                "WebPush:Subject must be a mailto address or an absolute HTTPS URL.");
        }

        if (!TryDecodeBase64Url(settings.PublicKey, out var publicKey)
            || publicKey.Length != 65
            || publicKey[0] != 4)
        {
            errors.Add(
                "WebPush:PublicKey must be a URL-safe base64 uncompressed P-256 public key.");
        }

        if (!TryDecodeBase64Url(settings.PrivateKey, out var privateKey)
            || privateKey.Length != 32)
        {
            errors.Add(
                "WebPush:PrivateKey must be a URL-safe base64 32-byte P-256 private key.");
        }
        else if (publicKey.Length == 65
            && publicKey[0] == 4
            && !IsMatchingP256KeyPair(publicKey, privateKey))
        {
            errors.Add(
                "WebPush:PublicKey and WebPush:PrivateKey must be a matching valid P-256 key pair.");
        }

        if (settings.TimeToLiveSeconds is < 0 or > 2_419_200)
        {
            errors.Add(
                "WebPush:TimeToLiveSeconds must be between 0 and 2419200.");
        }

        var allowedHosts = settings.GetAllowedEndpointHosts();
        if (allowedHosts.Length == 0
            || allowedHosts.Any(host => !IsValidHostPattern(host)))
        {
            errors.Add(
                "WebPush:AllowedEndpointHosts must contain explicit host names or leading-wildcard subdomains.");
        }

        return errors;
    }

    private static bool IsValidHostPattern(string host)
    {
        if (host == "*" || host.Contains('/') || host.Contains(':'))
        {
            return false;
        }

        var candidate = host.StartsWith("*.", StringComparison.Ordinal)
            ? host[2..]
            : host;
        return !string.IsNullOrWhiteSpace(candidate)
            && Uri.CheckHostName(candidate) == UriHostNameType.Dns;
    }

    private static bool IsMatchingP256KeyPair(
        byte[] publicKey,
        byte[] privateKey)
    {
        try
        {
            using var key = ECDsa.Create(new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                D = privateKey,
                Q = new ECPoint
                {
                    X = publicKey[1..33],
                    Y = publicKey[33..65],
                },
            });
            var message = new byte[] { 1, 2, 3, 4 };
            var signature = key.SignData(
                message,
                HashAlgorithmName.SHA256);
            return key.VerifyData(
                message,
                signature,
                HashAlgorithmName.SHA256);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private static bool IsValidSubject(string? subject)
    {
        if (string.IsNullOrWhiteSpace(subject))
        {
            return false;
        }

        if (subject.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
        {
            return MailAddress.TryCreate(subject[7..], out _);
        }

        return Uri.TryCreate(subject, UriKind.Absolute, out var uri)
            && uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            && !uri.IsLoopback;
    }

    internal static bool TryDecodeBase64Url(string? value, out byte[] bytes)
    {
        bytes = Array.Empty<byte>();
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        try
        {
            var normalized = value.Replace('-', '+').Replace('_', '/');
            normalized += (normalized.Length % 4) switch
            {
                2 => "==",
                3 => "=",
                _ => string.Empty,
            };
            bytes = Convert.FromBase64String(normalized);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
