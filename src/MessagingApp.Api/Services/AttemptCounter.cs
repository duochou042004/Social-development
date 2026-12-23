using Microsoft.Extensions.Caching.Memory;
using StackExchange.Redis;

namespace MessagingApp.Api.Services;

// Atomic fixed-window counters for abuse limits (F-03). The window starts at the first
// increment and is not extended by later ones.
public interface IAttemptCounter
{
    Task<long> IncrementAsync(string key, TimeSpan window);
    // Time until the window ends; zero when there is none.
    Task<TimeSpan> RemainingAsync(string key);
    Task ResetAsync(string key);
}

// Shared by all API nodes. Errors reach the caller: a limit that cannot be checked must
// not let the request through.
public sealed class RedisAttemptCounter : IAttemptCounter
{
    // One script, so a crash between the two commands cannot leave a counter without expiry.
    private const string IncrementScript = """
        local count = redis.call('INCR', KEYS[1])
        if count == 1 then redis.call('PEXPIRE', KEYS[1], ARGV[1]) end
        return count
        """;

    private readonly IConnectionMultiplexer _redis;

    public RedisAttemptCounter(IConnectionMultiplexer redis) => _redis = redis;

    public async Task<long> IncrementAsync(string key, TimeSpan window)
        => (long)await _redis.GetDatabase().ScriptEvaluateAsync(
            IncrementScript, [KeyFor(key)], [(long)window.TotalMilliseconds]);

    public async Task<TimeSpan> RemainingAsync(string key)
        => await _redis.GetDatabase().KeyTimeToLiveAsync(KeyFor(key)) ?? TimeSpan.Zero;

    public Task ResetAsync(string key) => _redis.GetDatabase().KeyDeleteAsync(KeyFor(key));

    internal static RedisKey KeyFor(string key) => $"messaging-attempts:{key}";
}

// Single instance without Redis, like the in-memory OTP cache.
public sealed class InMemoryAttemptCounter : IAttemptCounter
{
    private sealed class Window
    {
        public long Count;
        public DateTimeOffset End;
    }

    private readonly IMemoryCache _cache;
    private readonly object _sync = new();

    public InMemoryAttemptCounter(IMemoryCache cache) => _cache = cache;

    public Task<long> IncrementAsync(string key, TimeSpan window)
    {
        lock (_sync)
        {
            var current = _cache.GetOrCreate(CacheKey(key), entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = window;
                return new Window { End = DateTimeOffset.UtcNow + window };
            })!;
            return Task.FromResult(++current.Count);
        }
    }

    public Task<TimeSpan> RemainingAsync(string key)
        => Task.FromResult(_cache.TryGetValue(CacheKey(key), out Window? current)
            ? current!.End - DateTimeOffset.UtcNow
            : TimeSpan.Zero);

    public Task ResetAsync(string key)
    {
        lock (_sync)
        {
            _cache.Remove(CacheKey(key));
        }

        return Task.CompletedTask;
    }

    private static string CacheKey(string key) => $"attempts:{key}";
}
