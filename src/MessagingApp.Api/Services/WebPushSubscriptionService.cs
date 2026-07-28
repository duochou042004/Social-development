using System.Security.Cryptography;
using System.Text;
using MessagingApp.Api.Configuration;
using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MessagingApp.Api.Services;

public sealed record WebPushSubscriptionInput(
    string Endpoint,
    string P256dh,
    string Auth,
    string? DeviceName);

public interface IWebPushSubscriptionService
{
    string? Validate(WebPushSubscriptionInput input);
    Task<WebPushSubscription> RegisterAsync(
        Guid userId,
        WebPushSubscriptionInput input);
    Task<bool> UnregisterAsync(Guid userId, string endpoint);
}

public sealed class WebPushSubscriptionService : IWebPushSubscriptionService
{
    private readonly MessagingDbContext _db;
    private readonly WebPushSettings _settings;

    public WebPushSubscriptionService(
        MessagingDbContext db,
        IOptions<WebPushSettings> settings)
    {
        _db = db;
        _settings = settings.Value;
    }

    public string? Validate(WebPushSubscriptionInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Endpoint)
            || input.Endpoint.Length > 2048
            || !Uri.TryCreate(input.Endpoint, UriKind.Absolute, out var endpoint)
            || !_settings.IsEndpointAllowed(endpoint))
        {
            return "The push endpoint is not an allowed HTTPS push-service URL.";
        }

        if (!WebPushSettingsValidator.TryDecodeBase64Url(
                input.P256dh,
                out var publicKey)
            || publicKey.Length != 65
            || publicKey[0] != 4)
        {
            return "The p256dh key must be a URL-safe base64 P-256 public key.";
        }

        if (!WebPushSettingsValidator.TryDecodeBase64Url(
                input.Auth,
                out var authSecret)
            || authSecret.Length != 16)
        {
            return "The auth key must be a URL-safe base64 16-byte secret.";
        }

        if (input.DeviceName?.Length > 200)
        {
            return "The device name cannot exceed 200 characters.";
        }

        return null;
    }

    public async Task<WebPushSubscription> RegisterAsync(
        Guid userId,
        WebPushSubscriptionInput input)
    {
        var endpoint = new Uri(input.Endpoint).AbsoluteUri;
        var endpointHash = HashEndpoint(endpoint);
        var subscription = await _db.WebPushSubscriptions
            .FirstOrDefaultAsync(item => item.EndpointHash == endpointHash);
        var isNew = subscription == null;

        if (subscription == null)
        {
            subscription = new WebPushSubscription
            {
                UserId = userId,
                Endpoint = endpoint,
                EndpointHash = endpointHash,
                P256dh = input.P256dh,
                Auth = input.Auth,
                DeviceName = NormalizeDeviceName(input.DeviceName),
            };
            _db.WebPushSubscriptions.Add(subscription);
        }
        else
        {
            if (!subscription.Endpoint.Equals(
                    endpoint,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "A push endpoint hash collision was detected.");
            }

            // A browser subscription belongs to the currently authenticated
            // account. Transferring it prevents notifications for a prior
            // account after users switch accounts in the same browser.
            subscription.UserId = userId;
            subscription.P256dh = input.P256dh;
            subscription.Auth = input.Auth;
            subscription.DeviceName =
                NormalizeDeviceName(input.DeviceName)
                ?? subscription.DeviceName;
            subscription.LastUsedAt = DateTime.UtcNow;
        }

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException) when (isNew)
        {
            // Two tabs can synchronize the same browser subscription at once.
            // The endpoint-hash unique index is authoritative; if another
            // request won the race, update that row instead of returning 500.
            _db.Entry(subscription).State = EntityState.Detached;
            subscription = await _db.WebPushSubscriptions
                .FirstOrDefaultAsync(
                    item => item.EndpointHash == endpointHash);
            if (subscription == null
                || !subscription.Endpoint.Equals(
                    endpoint,
                    StringComparison.Ordinal))
            {
                throw;
            }

            subscription.UserId = userId;
            subscription.P256dh = input.P256dh;
            subscription.Auth = input.Auth;
            subscription.DeviceName =
                NormalizeDeviceName(input.DeviceName)
                ?? subscription.DeviceName;
            subscription.LastUsedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }
        return subscription;
    }

    public async Task<bool> UnregisterAsync(Guid userId, string endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint)
            || endpoint.Length > 2048
            || !Uri.TryCreate(endpoint, UriKind.Absolute, out var endpointUri))
        {
            return false;
        }

        var normalizedEndpoint = endpointUri.AbsoluteUri;
        var endpointHash = HashEndpoint(normalizedEndpoint);
        var subscription = await _db.WebPushSubscriptions
            .FirstOrDefaultAsync(item =>
                item.UserId == userId
                && item.EndpointHash == endpointHash
                && item.Endpoint == normalizedEndpoint);
        if (subscription == null)
        {
            return false;
        }

        _db.WebPushSubscriptions.Remove(subscription);
        await _db.SaveChangesAsync();
        return true;
    }

    internal static string HashEndpoint(string endpoint)
        => Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(endpoint)));

    private static string? NormalizeDeviceName(string? deviceName)
        => string.IsNullOrWhiteSpace(deviceName)
            ? null
            : deviceName.Trim();
}
