using MessagingApp.Api.Services;
using MessagingApp.Tests.Integration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using StackExchange.Redis;
using Xunit;

namespace MessagingApp.Tests;

public class AttemptCounterTests
{
    [Fact]
    public async Task InMemory_ParallelIncrements_AreAllCounted()
    {
        var counter = OtpServiceTests.NewCounter();

        var counts = await Task.WhenAll(Enumerable.Range(0, 100)
            .Select(_ => Task.Run(() => counter.IncrementAsync("k", TimeSpan.FromMinutes(1)))));

        Assert.Equal(Enumerable.Range(1, 100).Select(i => (long)i), counts.Order());
    }

    [Fact]
    public async Task InMemory_WindowStartsAtTheFirstIncrement()
    {
        var counter = OtpServiceTests.NewCounter();
        await AssertFixedWindowAsync(counter, "k");
    }

    // The two-node acceptance criterion: budget and cooldown hold across API nodes.
    [RedisFact]
    public async Task Redis_TwoNodesShareTheBudgetAndTheCooldown()
    {
        await using var redisA = await ConnectionMultiplexer.ConnectAsync(RedisFactAttribute.ConnectionString!);
        await using var redisB = await ConnectionMultiplexer.ConnectAsync(RedisFactAttribute.ConnectionString!);
        var cache = new FakeDistributedCache(); // stands for the Redis OTP cache both nodes use
        var nodes = new[] { redisA, redisB }
            .Select(redis => new OtpService(cache, new RedisAttemptCounter(redis), NullLogger<OtpService>.Instance))
            .ToArray();
        var email = $"{Guid.NewGuid():N}@example.com";

        Assert.True(await nodes[0].TryStartSendAsync(email));
        Assert.False(await nodes[1].TryStartSendAsync(email));

        var otp = await nodes[0].GenerateOtpAsync(email);
        for (var i = 0; i < OtpService.MaxAttempts; i++)
        {
            Assert.False(await nodes[i % 2].ValidateOtpAsync(email, OtpServiceTests.WrongCode(otp)));
        }

        Assert.False(await nodes[0].ValidateOtpAsync(email, otp));
        Assert.False(await nodes[1].ValidateOtpAsync(email, otp));
    }

    [RedisFact]
    public async Task Redis_ParallelIncrementsAreAllCounted_AndTheWindowIsFixed()
    {
        await using var redis = await ConnectionMultiplexer.ConnectAsync(RedisFactAttribute.ConnectionString!);
        var counter = new RedisAttemptCounter(redis);
        var key = $"test-{Guid.NewGuid():N}";

        var counts = await Task.WhenAll(Enumerable.Range(0, 100)
            .Select(_ => counter.IncrementAsync(key, TimeSpan.FromMinutes(1))));

        Assert.Equal(Enumerable.Range(1, 100).Select(i => (long)i), counts.Order());
        await counter.ResetAsync(key);
        await AssertFixedWindowAsync(counter, key);
    }

    [Theory]
    [InlineData("", typeof(InMemoryAttemptCounter))]
    [InlineData("127.0.0.1:1,connectTimeout=200,connectRetry=0", typeof(RedisAttemptCounter))]
    public void Registration_FollowsTheRedisSetting(string redis, Type expected)
    {
        Type? registered = null;
        using var factory = new ApiWebApplicationFactory
        {
            BeforeTestDoubles = services => registered = services
                .Last(d => d.ServiceType == typeof(IAttemptCounter)).ImplementationType,
        };
        using var host = factory.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:RedisConnection", redis));
        _ = host.Services;

        Assert.Equal(expected, registered);
    }

    private static async Task AssertFixedWindowAsync(IAttemptCounter counter, string key)
    {
        var window = TimeSpan.FromMilliseconds(600);
        Assert.Equal(TimeSpan.Zero, await counter.RemainingAsync(key));
        Assert.Equal(1, await counter.IncrementAsync(key, window));
        await Task.Delay(400);
        await counter.IncrementAsync(key, window);
        // About 200 ms are left; a window that slides would have 600 ms. Task.Delay can end a little early.
        Assert.InRange(await counter.RemainingAsync(key), TimeSpan.FromMilliseconds(1), TimeSpan.FromMilliseconds(300));
        await Task.Delay(400);

        // 800 ms after the first increment, 400 ms after the last one.
        Assert.Equal(1, await counter.IncrementAsync(key, window));
    }
}
