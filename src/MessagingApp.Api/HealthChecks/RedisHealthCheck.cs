using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace MessagingApp.Api.HealthChecks;

// Readiness check for Redis (OTP cache + SignalR backplane). Registered only when
// a Redis connection is configured.
public class RedisHealthCheck : IHealthCheck
{
    private readonly IConnectionMultiplexer _multiplexer;

    public RedisHealthCheck(IConnectionMultiplexer multiplexer) => _multiplexer = multiplexer;

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await _multiplexer.GetDatabase().PingAsync();
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Redis check failed.", ex);
        }
    }
}
