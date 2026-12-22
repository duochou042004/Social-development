using StackExchange.Redis;

namespace MessagingApp.Api.Services;

// Presence shared by all API nodes (F-08, ADR-0004 points 2-4). Each user has one Redis
// sorted set of connection IDs scored by expiry time. The node that holds a connection
// renews it on every heartbeat, so connections of a crashed node expire after
// ConnectionTtl. When Redis is unavailable a node answers from its own connections:
// users connected elsewhere look offline, so they get a push instead of the realtime
// events gated on presence, until the next heartbeat restores the shared state.
public sealed class RedisConnectionRegistry : BackgroundService, IConnectionRegistry
{
    // Expiry uses the Redis clock, so clock differences between nodes do not matter.
    private const string Now = """
        local t = redis.call('TIME')
        local now = t[1] * 1000 + math.floor(t[2] / 1000)
        """;

    // KEYS[1] = user key, ARGV[1] = TTL in ms, ARGV[2..] = connection IDs.
    private const string RenewScript = Now + "\n" + """
        redis.call('ZREMRANGEBYSCORE', KEYS[1], '-inf', now)
        for i = 2, #ARGV do redis.call('ZADD', KEYS[1], now + ARGV[1], ARGV[i]) end
        redis.call('PEXPIRE', KEYS[1], ARGV[1])
        """;

    private const string IsOnlineScript = Now + "\n" + """
        return redis.call('ZCOUNT', KEYS[1], '(' .. now, '+inf')
        """;

    private readonly ConnectionRegistry _local = new();
    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedisConnectionRegistry> _logger;

    public RedisConnectionRegistry(IConnectionMultiplexer redis, ILogger<RedisConnectionRegistry> logger)
    {
        _redis = redis;
        _logger = logger;
    }

    // Three heartbeats per TTL, so one or two missed heartbeats do not drop a live user.
    public TimeSpan ConnectionTtl { get; init; } = TimeSpan.FromSeconds(90);

    public TimeSpan HeartbeatInterval { get; init; } = TimeSpan.FromSeconds(30);

    public static RedisKey KeyFor(Guid userId) => $"messaging-presence:{userId}";

    public async Task AddConnectionAsync(Guid userId, string connectionId)
    {
        _local.AddConnection(userId, connectionId);
        await RenewAsync(userId, [connectionId]);
    }

    public async Task<bool> RemoveConnectionAsync(Guid userId, string connectionId)
    {
        if (!_local.RemoveConnection(userId, connectionId))
        {
            return false;
        }

        await RemoveFromRedisAsync(userId, connectionId);
        return true;
    }

    public async Task<bool> IsOnlineAsync(Guid userId)
        => _local.IsOnline(userId)
            || await TryRedisAsync(async db =>
                (long)await db.ScriptEvaluateAsync(IsOnlineScript, [KeyFor(userId)]) > 0);

    // Includes expired entries: a live node that missed heartbeats still holds them.
    public async Task<IReadOnlyCollection<string>> GetConnectionsAsync(Guid userId)
    {
        var connectionIds = _local.GetConnections(userId).ToHashSet(StringComparer.Ordinal);
        await TryRedisAsync(async db =>
        {
            connectionIds.UnionWith((await db.SortedSetRangeByRankAsync(KeyFor(userId))).Select(id => id.ToString()));
            return true;
        });
        return connectionIds;
    }

    // One heartbeat: renews every connection this node holds.
    public Task RefreshAsync()
        => Task.WhenAll(_local.Snapshot().Select(async user =>
        {
            await RenewAsync(user.Key, user.Value);

            // A connection that closed while the renewal was in flight may have been
            // written back after its removal; remove it again.
            foreach (var connectionId in user.Value.Where(id => !_local.Contains(user.Key, id)))
            {
                await RemoveFromRedisAsync(user.Key, connectionId);
            }
        }));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(HeartbeatInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                if (!_redis.IsConnected)
                {
                    _logger.LogWarning("Redis is unavailable; presence covers only this node's connections");
                    continue;
                }

                try
                {
                    await RefreshAsync();
                }
                catch (Exception ex)
                {
                    // An unhandled exception here would stop the API host.
                    _logger.LogError(ex, "Presence heartbeat failed");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Host shutdown.
        }
    }

    private Task RenewAsync(Guid userId, string[] connectionIds)
        => TryRedisAsync(async db =>
        {
            RedisValue[] args = [(long)ConnectionTtl.TotalMilliseconds, .. connectionIds.Select(id => (RedisValue)id)];
            await db.ScriptEvaluateAsync(RenewScript, [KeyFor(userId)], args);
            return true;
        });

    private Task RemoveFromRedisAsync(Guid userId, string connectionId)
        => TryRedisAsync(db => db.SortedSetRemoveAsync(KeyFor(userId), connectionId));

    // Returns false when Redis is down or fails. Presence is best effort, so no failure may
    // reach the hub. The IsConnected check avoids waiting for the command timeout on every
    // call during an outage.
    private async Task<bool> TryRedisAsync(Func<IDatabase, Task<bool>> command)
    {
        if (!_redis.IsConnected)
        {
            return false;
        }

        try
        {
            return await command(_redis.GetDatabase());
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis presence command failed");
            return false;
        }
    }
}
