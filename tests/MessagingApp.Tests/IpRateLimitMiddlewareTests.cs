using System.Net;
using MessagingApp.Api.Configuration;
using MessagingApp.Api.Middleware;
using MessagingApp.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using StackExchange.Redis;
using Xunit;

namespace MessagingApp.Tests;

// T3.6 part (c): order of the rules and use of Redis, without the HTTP pipeline.
public class IpRateLimitMiddlewareTests
{
    private readonly Mock<IAttemptCounter> _counter = new();

    [Fact]
    public async Task ShorterWindow_IsCheckedFirst_AndItsRefusalDoesNotCountForTheLongerOne()
    {
        _counter.Setup(c => c.IncrementAsync(It.IsAny<string>(), TimeSpan.FromMinutes(1))).ReturnsAsync(2);
        var middleware = Create(("*:/x", "1h"), ("*", "1m"));

        Assert.Equal(429, await SendAsync(middleware));

        _counter.Verify(c => c.IncrementAsync(It.IsAny<string>(), TimeSpan.FromHours(1)), Times.Never);
    }

    [Fact]
    public async Task Redis_IsUsedAgainAfterAPause()
    {
        _counter.SetupSequence(c => c.IncrementAsync(It.IsAny<string>(), It.IsAny<TimeSpan>()))
            .ThrowsAsync(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down"))
            .ReturnsAsync(2);
        var middleware = Create(("*", "1m"));

        Assert.Equal(200, await SendAsync(middleware)); // counted in the process
        await Task.Delay(IpRateLimitMiddleware.RedisPause + TimeSpan.FromMilliseconds(100));

        Assert.Equal(429, await SendAsync(middleware));
        _counter.Verify(c => c.IncrementAsync(It.IsAny<string>(), It.IsAny<TimeSpan>()), Times.Exactly(2));
    }

    private IpRateLimitMiddleware Create(params (string Endpoint, string Period)[] rules) => new(
        _ => Task.CompletedTask,
        _counter.Object,
        new MemoryCache(new MemoryCacheOptions()),
        Options.Create(new IpRateLimitSettings
        {
            GeneralRules = rules
                .Select(r => new IpRateLimitSettings.Rule { Endpoint = r.Endpoint, Period = r.Period, Limit = "1" })
                .ToArray(),
        }),
        NullLogger<IpRateLimitMiddleware>.Instance);

    private static async Task<int> SendAsync(IpRateLimitMiddleware middleware)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Loopback;
        context.Request.Method = "GET";
        context.Request.Path = "/x";
        await middleware.InvokeAsync(context);
        return context.Response.StatusCode;
    }
}
