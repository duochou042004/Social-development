using MessagingApp.Api.Services;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MessagingApp.Api.HealthChecks;

public sealed class MediaStorageHealthCheck : IHealthCheck
{
    private readonly IMediaObjectStorage _storage;

    public MediaStorageHealthCheck(IMediaObjectStorage storage)
    {
        _storage = storage;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _storage.CheckHealthAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy(
                "Media object storage is unavailable.",
                exception);
        }
    }
}
