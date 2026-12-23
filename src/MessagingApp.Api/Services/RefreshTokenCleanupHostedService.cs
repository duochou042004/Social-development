using Microsoft.EntityFrameworkCore;
using MessagingApp.Api.Data;

namespace MessagingApp.Api.Services;

/// <summary>
/// Deletes refresh tokens past their expiry every hour. Revoked tokens stay until then, because a
/// rotated token must be recognized when it is used again.
/// </summary>
public class RefreshTokenCleanupHostedService : BackgroundService
{
    internal const int BatchSize = 1000;
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<RefreshTokenCleanupHostedService> _logger;

    public RefreshTokenCleanupHostedService(
        IServiceScopeFactory scopeFactory,
        ILogger<RefreshTokenCleanupHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            do
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<MessagingDbContext>();
                    var deleted = await DeleteExpiredAsync(db, stoppingToken);
                    if (deleted > 0) _logger.LogInformation("Deleted {Count} expired refresh tokens", deleted);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "Failed deleting expired refresh tokens");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    // In batches, so that a large backlog does not hold locks on the table for long.
    public static async Task<int> DeleteExpiredAsync(MessagingDbContext db, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var total = 0;
        int deleted;
        do
        {
            deleted = await db.RefreshTokens
                .Where(rt => rt.ExpiresAt < now)
                .OrderBy(rt => rt.ExpiresAt)
                .Take(BatchSize)
                .ExecuteDeleteAsync(cancellationToken);
            total += deleted;
        }
        while (deleted == BatchSize);

        return total;
    }
}
