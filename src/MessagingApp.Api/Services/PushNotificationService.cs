using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using MessagingApp.Api.Data;
using MessagingApp.Api.Models;

namespace MessagingApp.Api.Services;

public class PushNotificationPayload
{
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public Guid ConversationId { get; set; }
    public Guid? GroupId { get; set; }
    public string? MessageId { get; set; }
    public string? AvatarUrl { get; set; }
    /// <summary>
    /// Optional category — used for client-side aggregation/grouping.
    /// </summary>
    public string? Tag { get; set; }
}

public interface IPushNotificationService
{
    Task RegisterTokenAsync(Guid userId, string token, string platform, string? deviceName);
    Task UnregisterTokenAsync(Guid userId, string token);
    Task<bool> SendToUserAsync(Guid userId, PushNotificationPayload payload);
    Task<int> SendToUsersAsync(IEnumerable<Guid> userIds, PushNotificationPayload payload);
}

/// <summary>
/// Stub push provider. Logs notifications to console and keeps an in-memory
/// per-user debounce window (5s) to aggregate group bursts into a single
/// "X new messages in <Group>" notification — same UX strategy as
/// Messenger/Telegram. Swap with FCM/APNS provider later by replacing
/// <see cref="DispatchAsync"/>.
/// </summary>
public class ConsolePushNotificationService : IPushNotificationService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ConsolePushNotificationService> _logger;

    private static readonly TimeSpan AggregationWindow = TimeSpan.FromSeconds(5);

    private record PendingBucket(Guid UserId, Guid ConversationId)
    {
        public int Count;
        public PushNotificationPayload Last = new();
        public DateTime FirstAt;
        public CancellationTokenSource? Cts;
    }

    private readonly ConcurrentDictionary<(Guid UserId, Guid ConversationId), PendingBucket> _buckets = new();

    public ConsolePushNotificationService(IServiceScopeFactory scopeFactory, ILogger<ConsolePushNotificationService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task RegisterTokenAsync(Guid userId, string token, string platform, string? deviceName)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MessagingDbContext>();

        var existing = await db.DeviceTokens
            .FirstOrDefaultAsync(t => t.UserId == userId && t.Token == token);

        if (existing != null)
        {
            existing.LastUsedAt = DateTime.UtcNow;
            existing.Platform = platform;
            existing.DeviceName = deviceName ?? existing.DeviceName;
        }
        else
        {
            db.DeviceTokens.Add(new DeviceToken
            {
                UserId = userId,
                Token = token,
                Platform = platform,
                DeviceName = deviceName,
            });
        }

        await db.SaveChangesAsync();
        _logger.LogInformation("Registered push token for user {UserId} on {Platform}", userId, platform);
    }

    public async Task UnregisterTokenAsync(Guid userId, string token)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MessagingDbContext>();
        var rows = await db.DeviceTokens
            .Where(t => t.UserId == userId && t.Token == token)
            .ExecuteDeleteAsync();
        if (rows > 0)
        {
            _logger.LogInformation("Unregistered push token for user {UserId}", userId);
        }
    }

    public Task<bool> SendToUserAsync(Guid userId, PushNotificationPayload payload)
    {
        var key = (userId, payload.ConversationId);
        var bucket = _buckets.GetOrAdd(key, _ => new PendingBucket(userId, payload.ConversationId)
        {
            FirstAt = DateTime.UtcNow,
        });

        lock (bucket)
        {
            bucket.Count++;
            bucket.Last = payload;
            bucket.Cts?.Cancel();
            bucket.Cts = new CancellationTokenSource();
        }

        var ct = bucket.Cts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(AggregationWindow, ct);
            }
            catch (TaskCanceledException) { return; }

            if (!_buckets.TryRemove(key, out var b)) return;
            await DispatchAsync(b);
        });

        return Task.FromResult(true);
    }

    public async Task<int> SendToUsersAsync(IEnumerable<Guid> userIds, PushNotificationPayload payload)
    {
        var sent = 0;
        foreach (var uid in userIds.Distinct())
        {
            if (await SendToUserAsync(uid, payload)) sent++;
        }
        return sent;
    }

    private async Task DispatchAsync(PendingBucket bucket)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MessagingDbContext>();

        var tokens = await db.DeviceTokens
            .Where(t => t.UserId == bucket.UserId)
            .Select(t => new { t.Token, t.Platform })
            .ToListAsync();

        var title = bucket.Last.Title;
        var body = bucket.Count > 1
            ? $"{bucket.Count} new messages: {bucket.Last.Body}"
            : bucket.Last.Body;

        if (tokens.Count == 0)
        {
            _logger.LogInformation("[PUSH/no-token] user={UserId} title=\"{Title}\" body=\"{Body}\"",
                bucket.UserId, title, body);
            return;
        }

        foreach (var t in tokens)
        {
            // Real provider would POST to FCM/APNS here. Stub logs only.
            _logger.LogInformation(
                "[PUSH/{Platform}] user={UserId} token={TokenPrefix}... title=\"{Title}\" body=\"{Body}\" conv={ConvId}",
                t.Platform, bucket.UserId,
                t.Token.Length > 12 ? t.Token[..12] : t.Token,
                title, body, bucket.ConversationId);
        }
    }
}
