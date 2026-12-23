using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using MessagingApp.Api.Configuration;
using MessagingApp.Api.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using IPNetwork = System.Net.IPNetwork;

namespace MessagingApp.Api.Middleware;

// IP limits shared by all API nodes (F-03, F-19). Each rule counts per client address, method
// and path, so the general rule limits every endpoint on its own.
public sealed class IpRateLimitMiddleware
{
    private sealed record Rule(string Endpoint, string Period, TimeSpan Window, long Limit);

    private static readonly TimeSpan RedisTimeout = TimeSpan.FromSeconds(1);
    // After a failure, so that not every request of an outage waits for the timeout.
    internal static readonly TimeSpan RedisPause = TimeSpan.FromSeconds(5);

    private readonly RequestDelegate _next;
    private readonly IAttemptCounter _counter;
    private readonly InMemoryAttemptCounter _local;
    private readonly ILogger<IpRateLimitMiddleware> _logger;
    private readonly Rule[] _rules;
    private readonly string[] _exemptEndpoints;
    private readonly IPNetwork[] _exemptNetworks;
    private long _redisPausedUntil;

    public IpRateLimitMiddleware(
        RequestDelegate next,
        IAttemptCounter counter,
        IMemoryCache cache,
        IOptions<IpRateLimitSettings> options,
        ILogger<IpRateLimitMiddleware> logger)
    {
        _next = next;
        _counter = counter;
        _local = new InMemoryAttemptCounter(cache);
        _logger = logger;

        var settings = options.Value;
        // Shortest window first: a request that it refuses does not count for the longer ones.
        _rules = settings.GeneralRules
            .Select(r => new Rule(
                IpRateLimitSettings.ParseEndpoint(r.Endpoint), r.Period, IpRateLimitSettings.ParsePeriod(r.Period),
                IpRateLimitSettings.ParseLimit(r.Limit)))
            .OrderBy(r => r.Window)
            .ToArray();
        _exemptEndpoints = settings.EndpointWhitelist.Select(IpRateLimitSettings.ParseEndpoint).ToArray();
        _exemptNetworks = settings.IpWhitelist.Select(IpRateLimitSettings.ParseNetwork).ToArray();
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var client = IpRateLimitSettings.Unmap(context.Connection.RemoteIpAddress ?? IPAddress.None);
        var verb = context.Request.Method.ToLowerInvariant();
        var path = IpRateLimitSettings.NormalizePath(context.Request.Path.ToString());
        bool Matches(string endpoint) => endpoint == "*" || endpoint == $"*:{path}" || endpoint == $"{verb}:{path}";

        if (!_exemptEndpoints.Any(Matches) && !_exemptNetworks.Any(n => n.Contains(client)))
        {
            // Hashed: a path can be long, and it can hold an invite code.
            var target = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{verb}:{path}")));
            foreach (var rule in _rules.Where(r => Matches(r.Endpoint)))
            {
                if (await CheckAsync(rule, client, $"ip:{client}:{rule.Endpoint}:{rule.Period}:{target}") is { } retryAfter)
                {
                    await RefuseAsync(context, rule, retryAfter);
                    return;
                }
            }
        }

        await _next(context);
    }

    // The time until the client can try again, or null when the request is allowed.
    private async Task<TimeSpan?> CheckAsync(Rule rule, IPAddress client, string key)
    {
        if (Environment.TickCount64 < Volatile.Read(ref _redisPausedUntil))
        {
            return await CountAsync(_local, rule, client, key);
        }

        try
        {
            return await CountAsync(_counter, rule, client, key).WaitAsync(RedisTimeout);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            // Without Redis each node limits alone, so an outage does not stop the whole API.
            // The OTP service still refuses to work without its counters.
            Volatile.Write(ref _redisPausedUntil, Environment.TickCount64 + (long)RedisPause.TotalMilliseconds);
            if (await _local.IncrementAsync("ip-limit-fallback", TimeSpan.FromMinutes(1)) == 1)
            {
                _logger.LogWarning(ex, "Redis is not available: IP limits count per API instance.");
            }

            return await CountAsync(_local, rule, client, key);
        }
    }

    private async Task<TimeSpan?> CountAsync(IAttemptCounter counter, Rule rule, IPAddress client, string key)
    {
        var count = await counter.IncrementAsync(key, rule.Window);
        if (count <= rule.Limit)
        {
            return null;
        }

        // Once per window, so a flood of requests does not become a flood of log lines.
        if (count == rule.Limit + 1)
        {
            _logger.LogWarning(
                "IP limit {Limit} per {Period} of {Endpoint} exceeded by {ClientIp}",
                rule.Limit, rule.Period, rule.Endpoint, client);
        }

        return await counter.RemainingAsync(key);
    }

    private static Task RefuseAsync(HttpContext context, Rule rule, TimeSpan retryAfter)
    {
        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.Response.ContentType = "text/plain";
        context.Response.Headers.RetryAfter =
            Math.Max(1, (long)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        return context.Response.WriteAsync(
            $"API calls quota exceeded! maximum admitted {rule.Limit} per {rule.Period}.");
    }
}
