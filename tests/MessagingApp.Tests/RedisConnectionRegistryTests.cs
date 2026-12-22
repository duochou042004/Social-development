using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using MessagingApp.Tests.Integration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using StackExchange.Redis;
using Xunit;

namespace MessagingApp.Tests;

// Runs only against a real Redis named by MESSAGING_TEST_REDIS (the CI backend job sets
// it to its service container); reported as skipped elsewhere.
public sealed class RedisFactAttribute : FactAttribute
{
    public static string? ConnectionString => Environment.GetEnvironmentVariable("MESSAGING_TEST_REDIS");

    public RedisFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            Skip = "Needs Redis: set MESSAGING_TEST_REDIS (host:port).";
        }
    }
}

public sealed class RedisTheoryAttribute : TheoryAttribute
{
    public RedisTheoryAttribute()
    {
        Skip = new RedisFactAttribute().Skip;
    }
}

// T3.2b (F-08, ADR-0004 points 3-4): two API nodes, each with its own multiplexer and
// registry, share one Redis and give the same presence and push decision.
public class RedisConnectionRegistryTwoNodeTests : IAsyncLifetime
{
    private readonly Guid _user = Guid.NewGuid();
    private readonly List<ConnectionMultiplexer> _multiplexers = new();
    private RedisConnectionRegistry _nodeA = null!;
    private RedisConnectionRegistry _nodeB = null!;

    private IDatabase Database => _multiplexers[0].GetDatabase();
    private RedisKey Key => RedisConnectionRegistry.KeyFor(_user);

    // xunit creates the class for skipped tests too, so connect only when configured.
    public async Task InitializeAsync()
    {
        if (!string.IsNullOrWhiteSpace(RedisFactAttribute.ConnectionString))
        {
            _nodeA = await NewNodeAsync();
            _nodeB = await NewNodeAsync();
        }
    }

    public async Task DisposeAsync()
    {
        if (_multiplexers.Count > 0)
        {
            await Database.KeyDeleteAsync(Key);
        }

        foreach (var multiplexer in _multiplexers)
        {
            await multiplexer.DisposeAsync();
        }
    }

    [RedisFact]
    public async Task ConnectionOnOneNode_IsOnlineOnBoth_UntilItDisconnects()
    {
        Assert.False(await _nodeB.IsOnlineAsync(_user));

        await _nodeA.AddConnectionAsync(_user, "a1");

        Assert.True(await _nodeA.IsOnlineAsync(_user));
        Assert.True(await _nodeB.IsOnlineAsync(_user));

        Assert.True(await _nodeA.RemoveConnectionAsync(_user, "a1"));

        Assert.False(await _nodeA.IsOnlineAsync(_user));
        Assert.False(await _nodeB.IsOnlineAsync(_user));
    }

    [RedisFact]
    public async Task ClosingOneOfTwoDevicesOnDifferentNodes_KeepsTheUserOnlineEverywhere()
    {
        await _nodeA.AddConnectionAsync(_user, "old");
        await _nodeB.AddConnectionAsync(_user, "new");

        await _nodeA.RemoveConnectionAsync(_user, "old");

        Assert.True(await _nodeA.IsOnlineAsync(_user));
        Assert.True(await _nodeB.IsOnlineAsync(_user));
    }

    [RedisFact]
    public async Task GetConnections_ListsTheConnectionsOfEveryNode()
    {
        await _nodeA.AddConnectionAsync(_user, "a1");
        await _nodeB.AddConnectionAsync(_user, "b1");

        Assert.Equal(["a1", "b1"], (await _nodeA.GetConnectionsAsync(_user)).Order());
        Assert.Equal(["a1", "b1"], (await _nodeB.GetConnectionsAsync(_user)).Order());
    }

    [RedisFact]
    public async Task BothNodes_MakeTheSamePushDecision()
    {
        Assert.False(await PushIsSuppressedAsync(_nodeA));
        Assert.False(await PushIsSuppressedAsync(_nodeB));

        await _nodeA.AddConnectionAsync(_user, "a1");

        Assert.True(await PushIsSuppressedAsync(_nodeA));
        Assert.True(await PushIsSuppressedAsync(_nodeB));
    }

    [RedisFact]
    public async Task ConnectionOfACrashedNode_ExpiresAfterTheTtl()
    {
        // The crashed node never disconnects and never sends another heartbeat.
        var crashed = await NewNodeAsync(TimeSpan.FromSeconds(1));
        await crashed.AddConnectionAsync(_user, "ghost");
        Assert.True(await _nodeB.IsOnlineAsync(_user));

        await WaitUntilAsync(async () => !await _nodeB.IsOnlineAsync(_user));
        await WaitUntilAsync(async () => !await Database.KeyExistsAsync(Key));
    }

    [RedisFact]
    public async Task StaleConnection_IsRemovedWhenALiveOneIsWritten()
    {
        var crashed = await NewNodeAsync(TimeSpan.FromSeconds(1));
        await crashed.AddConnectionAsync(_user, "ghost");
        await _nodeB.AddConnectionAsync(_user, "live");
        Assert.Equal(2, await Database.SortedSetLengthAsync(Key));

        await Task.Delay(1200);
        await _nodeB.RefreshAsync();

        var remaining = Assert.Single(await Database.SortedSetRangeByRankAsync(Key));
        Assert.Equal("live", remaining);
        Assert.True(await _nodeA.IsOnlineAsync(_user));
    }

    [RedisFact]
    public async Task Refresh_ExtendsTheExpiryOfOpenConnections()
    {
        await _nodeA.AddConnectionAsync(_user, "a1");
        var before = await Database.SortedSetScoreAsync(Key, "a1");

        await Task.Delay(50);
        await _nodeA.RefreshAsync();

        Assert.True(await Database.SortedSetScoreAsync(Key, "a1") > before);
    }

    [RedisFact]
    public async Task Heartbeat_RestoresPresenceAfterRedisLostItsData()
    {
        var node = await NewNodeAsync(heartbeat: TimeSpan.FromMilliseconds(50));
        await node.AddConnectionAsync(_user, "a1");
        await Database.KeyDeleteAsync(Key);

        await node.StartAsync(CancellationToken.None);
        try
        {
            await WaitUntilAsync(() => _nodeB.IsOnlineAsync(_user));
        }
        finally
        {
            await node.StopAsync(CancellationToken.None);
        }
    }

    [RedisFact]
    public async Task HeartbeatRacingADisconnect_DoesNotBringTheConnectionBack()
    {
        for (var i = 0; i < 100; i++)
        {
            await _nodeA.AddConnectionAsync(_user, $"c{i}");

            await Task.WhenAll(
                Task.Run(_nodeA.RefreshAsync),
                Task.Run(() => _nodeA.RemoveConnectionAsync(_user, $"c{i}")));

            Assert.False(await _nodeB.IsOnlineAsync(_user));
        }
    }

    private async Task<RedisConnectionRegistry> NewNodeAsync(TimeSpan? ttl = null, TimeSpan? heartbeat = null)
    {
        var multiplexer = await ConnectionMultiplexer.ConnectAsync(RedisFactAttribute.ConnectionString!);
        _multiplexers.Add(multiplexer);
        return new RedisConnectionRegistry(multiplexer, NullLogger<RedisConnectionRegistry>.Instance)
        {
            ConnectionTtl = ttl ?? TimeSpan.FromSeconds(90),
            HeartbeatInterval = heartbeat ?? TimeSpan.FromSeconds(30),
        };
    }

    private async Task<bool> PushIsSuppressedAsync(IConnectionRegistry node)
    {
        await using var db = new MessagingDbContext(new DbContextOptionsBuilder<MessagingDbContext>()
            .UseInMemoryDatabase($"two-node-{Guid.NewGuid():N}")
            .Options);
        var service = new NotificationDeliveryService(
            db, node, new NoWebPush(), new NoEmail(), NullLogger<NotificationDeliveryService>.Instance);

        var result = await service.DeliverAsync(
            _user,
            new PushNotificationPayload
            {
                Title = "Sender",
                Body = "Hello",
                ConversationId = Guid.NewGuid(),
                MessageId = "message-1",
                Tag = "conversation",
            },
            messageCount: 1);
        return result.SkippedOnline;
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!await condition())
        {
            await Task.Delay(50, timeout.Token);
        }
    }

    private sealed class NoWebPush : IWebPushSender
    {
        public Task SendAsync(WebPushSubscription subscription, string payload, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class NoEmail : IEmailSender
    {
        public Task<bool> SendOtpEmailAsync(string toEmail, string otp) => Task.FromResult(true);

        public Task<bool> SendNotificationEmailAsync(string toEmail, string title, string body) => Task.FromResult(true);
    }
}

public class RedisConnectionRegistryUnavailableTests
{
    // Redis down: a node still knows its own connections, never throws into the hub, and
    // treats everyone else as offline (an extra push rather than a missed one).
    [Fact]
    public async Task RedisUnavailable_FallsBackToTheNodesOwnConnections()
    {
        await using var multiplexer = await ConnectionMultiplexer.ConnectAsync(
            "127.0.0.1:1,abortConnect=false,connectTimeout=200,connectRetry=0");
        var registry = new RedisConnectionRegistry(multiplexer, NullLogger<RedisConnectionRegistry>.Instance);
        var user = Guid.NewGuid();

        await registry.AddConnectionAsync(user, "conn-1");
        await registry.RefreshAsync();

        Assert.True(await registry.IsOnlineAsync(user));
        Assert.False(await registry.IsOnlineAsync(Guid.NewGuid()));
        Assert.Equal(["conn-1"], await registry.GetConnectionsAsync(user));
        Assert.True(await registry.RemoveConnectionAsync(user, "conn-1"));
        Assert.False(await registry.RemoveConnectionAsync(user, "conn-1"));
        Assert.False(await registry.IsOnlineAsync(user));
    }
}

// Failures and orderings that a real Redis does not produce on demand.
public class RedisConnectionRegistryFakeDatabaseTests
{
    private readonly Mock<IDatabase> _database = new();
    private readonly RedisConnectionRegistry _registry;
    private readonly Guid _user = Guid.NewGuid();

    public RedisConnectionRegistryFakeDatabaseTests()
    {
        var multiplexer = new Mock<IConnectionMultiplexer>();
        multiplexer.Setup(m => m.IsConnected).Returns(true);
        multiplexer.Setup(m => m.GetDatabase(It.IsAny<int>(), It.IsAny<object>())).Returns(_database.Object);
        _registry = new RedisConnectionRegistry(multiplexer.Object, NullLogger<RedisConnectionRegistry>.Instance);
    }

    [Fact]
    public async Task RenewalFinishingAfterTheDisconnect_IsUndone()
    {
        var calls = new List<string>();
        var renewal = new TaskCompletionSource<RedisResult>();
        SetupScript().Returns(Task.FromResult(RedisResult.Create(1)));
        _database.Setup(d => d.SortedSetRemoveAsync(It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<CommandFlags>()))
            .Callback(() => calls.Add("remove"))
            .ReturnsAsync(true);
        await _registry.AddConnectionAsync(_user, "c1");
        SetupScript().Returns(renewal.Task);

        var refresh = _registry.RefreshAsync();
        await _registry.RemoveConnectionAsync(_user, "c1");
        calls.Add("renewed");
        renewal.SetResult(RedisResult.Create(1));
        await refresh;

        Assert.Equal(["remove", "renewed", "remove"], calls);
    }

    // RedisCommandException is not a RedisException.
    [Fact]
    public async Task AnyCommandFailure_CountsAsOfflineAndDoesNotThrow()
    {
        SetupScript().ThrowsAsync(new RedisCommandException("refused"));

        Assert.False(await _registry.IsOnlineAsync(_user));
        await _registry.AddConnectionAsync(_user, "c1");
        Assert.True(await _registry.IsOnlineAsync(_user));
    }

    private Moq.Language.Flow.ISetup<IDatabase, Task<RedisResult>> SetupScript()
        => _database.Setup(d => d.ScriptEvaluateAsync(
            It.IsAny<string>(), It.IsAny<RedisKey[]>(), It.IsAny<RedisValue[]>(), It.IsAny<CommandFlags>()));
}

public class ConnectionRegistryRegistrationTests
{
    [Fact]
    public void WithoutRedis_PresenceIsInMemory()
    {
        using var factory = new ApiWebApplicationFactory();
        using var host = factory.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:RedisConnection", ""));

        Assert.IsType<ConnectionRegistry>(host.Services.GetRequiredService<IConnectionRegistry>());
    }

    [Fact]
    public void WithRedis_PresenceIsSharedAndTheHeartbeatRunsOnTheSameInstance()
    {
        using var factory = new ApiWebApplicationFactory();
        using var host = factory.WithWebHostBuilder(b => b.UseSetting(
            "ConnectionStrings:RedisConnection", "127.0.0.1:1,connectTimeout=200,connectRetry=0"));

        var registry = Assert.IsType<RedisConnectionRegistry>(host.Services.GetRequiredService<IConnectionRegistry>());

        Assert.Contains(host.Services.GetServices<IHostedService>(), service => ReferenceEquals(service, registry));
    }
}
