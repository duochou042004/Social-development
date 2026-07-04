using MessagingApp.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MessagingApp.Api.HealthChecks;

// Readiness check for SQL Server connectivity.
public class SqlServerHealthCheck : IHealthCheck
{
    private readonly MessagingDbContext _dbContext;

    public SqlServerHealthCheck(MessagingDbContext dbContext) => _dbContext = dbContext;

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var canConnect = await _dbContext.Database.CanConnectAsync(cancellationToken);
            return canConnect
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("SQL Server is not reachable.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("SQL Server check failed.", ex);
        }
    }
}

// Readiness check for MongoDB connectivity.
public class MongoDbHealthCheck : IHealthCheck
{
    private readonly MongoDbContext _mongo;

    public MongoDbHealthCheck(MongoDbContext mongo) => _mongo = mongo;

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await _mongo.PingAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("MongoDB check failed.", ex);
        }
    }
}
