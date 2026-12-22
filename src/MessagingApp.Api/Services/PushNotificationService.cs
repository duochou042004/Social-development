using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using MessagingApp.Api.Configuration;
using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WebPush;
using StoredWebPushSubscription =
    MessagingApp.Api.Models.WebPushSubscription;

namespace MessagingApp.Api.Services;

public class PushNotificationPayload
{
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public Guid ConversationId { get; set; }
    public Guid? GroupId { get; set; }
    public string? MessageId { get; set; }
    public string? AvatarUrl { get; set; }
    public string? Tag { get; set; }
}

public interface IPushNotificationService
{
    Task<bool> SendToUserAsync(
        Guid userId,
        PushNotificationPayload payload);
    Task<int> SendToUsersAsync(
        IEnumerable<Guid> userIds,
        PushNotificationPayload payload);
}

public sealed class WebPushDeliveryException : Exception
{
    public WebPushDeliveryException(
        HttpStatusCode? statusCode,
        Exception innerException)
        : base("The push service rejected the notification.", innerException)
    {
        StatusCode = statusCode;
    }

    public HttpStatusCode? StatusCode { get; }
}

public interface IWebPushSender
{
    Task SendAsync(
        StoredWebPushSubscription subscription,
        string payload,
        CancellationToken cancellationToken = default);
}

public sealed class WebPushSender : IWebPushSender, IDisposable
{
    private readonly WebPushClient _client = new();
    private readonly VapidDetails? _vapid;
    private readonly int _timeToLiveSeconds;

    public WebPushSender(IOptions<WebPushSettings> settings)
    {
        var value = settings.Value;
        if (value.IsConfigured)
        {
            _vapid = new VapidDetails(
                value.Subject,
                value.PublicKey,
                value.PrivateKey);
        }
        _timeToLiveSeconds = value.TimeToLiveSeconds;
    }

    public async Task SendAsync(
        StoredWebPushSubscription subscription,
        string payload,
        CancellationToken cancellationToken = default)
    {
        if (_vapid == null)
        {
            throw new InvalidOperationException(
                "Web Push is not configured.");
        }

        var target = new PushSubscription(
            subscription.Endpoint,
            subscription.P256dh,
            subscription.Auth);
        var options = new Dictionary<string, object>
        {
            ["vapidDetails"] = _vapid,
            ["TTL"] = _timeToLiveSeconds,
        };

        try
        {
            await _client.SendNotificationAsync(
                target,
                payload,
                options,
                cancellationToken);
        }
        catch (WebPushException exception)
        {
            throw new WebPushDeliveryException(
                exception.StatusCode,
                exception);
        }
    }

    public void Dispose()
    {
        _client.Dispose();
    }
}

public sealed record NotificationDeliveryResult(
    bool SkippedOnline,
    int PushesSent,
    int StaleSubscriptionsRemoved,
    bool EmailFallbackSent);

public interface INotificationDeliveryService
{
    Task<NotificationDeliveryResult> DeliverAsync(
        Guid userId,
        PushNotificationPayload payload,
        int messageCount);
}

public sealed class NotificationDeliveryService
    : INotificationDeliveryService
{
    private readonly MessagingDbContext _db;
    private readonly IConnectionRegistry _connectionRegistry;
    private readonly IWebPushSender _webPushSender;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<NotificationDeliveryService> _logger;

    public NotificationDeliveryService(
        MessagingDbContext db,
        IConnectionRegistry connectionRegistry,
        IWebPushSender webPushSender,
        IEmailSender emailSender,
        ILogger<NotificationDeliveryService> logger)
    {
        _db = db;
        _connectionRegistry = connectionRegistry;
        _webPushSender = webPushSender;
        _emailSender = emailSender;
        _logger = logger;
    }

    public async Task<NotificationDeliveryResult> DeliverAsync(
        Guid userId,
        PushNotificationPayload payload,
        int messageCount)
    {
        // A connected client receives the same event through SignalR and can
        // show a local browser notification when its tab is hidden.
        if (await _connectionRegistry.IsOnlineAsync(userId))
        {
            return new NotificationDeliveryResult(true, 0, 0, false);
        }

        var body = messageCount > 1
            ? $"{messageCount} new messages: {payload.Body}"
            : payload.Body;
        var serializedPayload = JsonSerializer.Serialize(new
        {
            title = payload.Title,
            body,
            icon = payload.AvatarUrl,
            tag = payload.Tag,
            data = new
            {
                url = $"/chat?conversationId={payload.ConversationId}",
                conversationId = payload.ConversationId,
                messageId = payload.MessageId,
            },
        });

        var subscriptions = await _db.WebPushSubscriptions
            .Where(item => item.UserId == userId)
            .ToListAsync();

        var sent = 0;
        var stale = 0;
        foreach (var subscription in subscriptions)
        {
            try
            {
                await _webPushSender.SendAsync(
                    subscription,
                    serializedPayload);
                subscription.LastUsedAt = DateTime.UtcNow;
                sent++;
            }
            catch (WebPushDeliveryException exception)
                when (exception.StatusCode is HttpStatusCode.Gone
                    or HttpStatusCode.NotFound)
            {
                _db.WebPushSubscriptions.Remove(subscription);
                stale++;
            }
            catch (Exception exception)
            {
                _logger.LogWarning(
                    exception,
                    "Web Push delivery failed for subscription {SubscriptionId}",
                    subscription.Id);
            }
        }

        if (subscriptions.Count > 0)
        {
            await _db.SaveChangesAsync();
        }

        if (sent > 0)
        {
            return new NotificationDeliveryResult(false, sent, stale, false);
        }

        var email = await _db.Users
            .Where(user => user.Id == userId)
            .Select(user => user.Email)
            .FirstOrDefaultAsync();
        if (string.IsNullOrWhiteSpace(email))
        {
            _logger.LogInformation(
                "[NOTIFY/no-destination] user={UserId} title=\"{Title}\"",
                userId,
                payload.Title);
            return new NotificationDeliveryResult(false, 0, stale, false);
        }

        var emailSent = await _emailSender.SendNotificationEmailAsync(
            email,
            payload.Title,
            body);
        return new NotificationDeliveryResult(false, 0, stale, emailSent);
    }
}

/// <summary>
/// Coalesces message bursts by user and conversation before delegating to the
/// durable Web Push/email delivery service.
/// </summary>
public sealed class AggregatingPushNotificationService
    : IPushNotificationService
{
    private static readonly TimeSpan AggregationWindow =
        TimeSpan.FromSeconds(5);

    private sealed record PendingBucket(
        Guid UserId,
        Guid ConversationId,
        int Count,
        PushNotificationPayload Last,
        CancellationTokenSource Cancellation);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AggregatingPushNotificationService> _logger;
    private readonly TimeSpan _aggregationWindow;
    private readonly ConcurrentDictionary<
        (Guid UserId, Guid ConversationId),
        PendingBucket> _buckets = new();

    public AggregatingPushNotificationService(
        IServiceScopeFactory scopeFactory,
        ILogger<AggregatingPushNotificationService> logger)
        : this(scopeFactory, logger, AggregationWindow)
    {
    }

    internal AggregatingPushNotificationService(
        IServiceScopeFactory scopeFactory,
        ILogger<AggregatingPushNotificationService> logger,
        TimeSpan aggregationWindow)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _aggregationWindow = aggregationWindow;
    }

    public Task<bool> SendToUserAsync(
        Guid userId,
        PushNotificationPayload payload)
    {
        var key = (userId, payload.ConversationId);
        PendingBucket bucket;
        while (true)
        {
            var cancellation = new CancellationTokenSource();
            if (_buckets.TryGetValue(key, out var current))
            {
                bucket = new PendingBucket(
                    userId,
                    payload.ConversationId,
                    current.Count + 1,
                    payload,
                    cancellation);
                if (_buckets.TryUpdate(key, bucket, current))
                {
                    current.Cancellation.Cancel();
                    current.Cancellation.Dispose();
                    break;
                }
            }
            else
            {
                bucket = new PendingBucket(
                    userId,
                    payload.ConversationId,
                    1,
                    payload,
                    cancellation);
                if (_buckets.TryAdd(key, bucket))
                {
                    break;
                }
            }

            cancellation.Dispose();
        }

        _ = DispatchAfterWindowAsync(
            key,
            bucket,
            bucket.Cancellation.Token);
        return Task.FromResult(true);
    }

    public async Task<int> SendToUsersAsync(
        IEnumerable<Guid> userIds,
        PushNotificationPayload payload)
    {
        var queued = 0;
        foreach (var userId in userIds.Distinct())
        {
            if (await SendToUserAsync(userId, payload))
            {
                queued++;
            }
        }

        return queued;
    }

    private async Task DispatchAfterWindowAsync(
        (Guid UserId, Guid ConversationId) key,
        PendingBucket bucket,
        CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(_aggregationWindow, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        var buckets = (ICollection<KeyValuePair<
            (Guid UserId, Guid ConversationId),
            PendingBucket>>)_buckets;
        if (!buckets.Remove(new KeyValuePair<
                (Guid UserId, Guid ConversationId),
                PendingBucket>(key, bucket)))
        {
            return;
        }

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var delivery = scope.ServiceProvider
                .GetRequiredService<INotificationDeliveryService>();
            await delivery.DeliverAsync(
                bucket.UserId,
                bucket.Last,
                bucket.Count);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Notification dispatch failed for user {UserId}",
                bucket.UserId);
        }
        finally
        {
            bucket.Cancellation.Dispose();
        }
    }
}
