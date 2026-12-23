using System.Net.Http.Json;
using MessagingApp.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Moq;
using StackExchange.Redis;
using Xunit;

namespace MessagingApp.Tests.Integration;

// T3.6 part (c), F-19 and F-03: the shipped IP limits, through the real pipeline.
[Collection(IntegrationCollection.Name)]
public class IpRateLimitTests(ApiWebApplicationFactory factory)
{
    private const string SendOtp = "/api/auth/send-otp";

    // A new client per test, because a Redis server keeps its counters between runs.
    private readonly string _client = $"2001:db8::{Random.Shared.Next(1, 0xffff):x}:{Random.Shared.Next(1, 0xffff):x}";

    [Theory]
    [InlineData("GET", "/api/none", 100, 60, "1m")]
    [InlineData("POST", SendOtp, 3, 300, "5m")]
    [InlineData("POST", "/api/auth/register", 5, 3600, "1h")]
    [InlineData("POST", "/api/auth/login", 10, 900, "15m")]
    public async Task EachRule_RefusesTheRequestAfterItsLimit(string method, string path, int limit, int seconds, string period)
    {
        using var node = Node();

        Assert.All(await SendAsync(node, method, path, limit), status => Assert.NotEqual(429, status));
        using var refused = await SendOneAsync(node, method, path, _client);

        Assert.Equal(429, (int)refused.StatusCode);
        Assert.InRange(refused.Headers.RetryAfter!.Delta!.Value.TotalSeconds, seconds - 30, seconds);
        Assert.Equal(
            $"API calls quota exceeded! maximum admitted {limit} per {period}.", await refused.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Limits_CountPerClientMethodAndPath_WhateverTheSpelling()
    {
        using var node = Node();
        await SendAsync(node, "POST", SendOtp, 3);

        await ExpectAsync(node, "POST", "/API/auth/Send-Otp/", 429);
        await ExpectAsync(node, "POST", "/api/auth/login", 400);
        await ExpectAsync(node, "GET", SendOtp, 405);
        using var other = await SendOneAsync(node, "POST", SendOtp, "203.0.113.77");
        Assert.Equal(400, (int)other.StatusCode);
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/health/ready")]
    public async Task HealthEndpoints_AreExempt(string path)
    {
        // The dependencies that /health/ready asks do not exist here.
        using var node = Node(services => services.Configure<HealthCheckServiceOptions>(o => o.Registrations.Clear()));

        Assert.DoesNotContain(429, await SendAsync(node, "GET", path, 101));
    }

    [Theory]
    [InlineData("127.0.0.1", "127.0.0.1")]
    [InlineData("127.0.0.1", "::ffff:127.0.0.1")]
    [InlineData("::ffff:127.0.0.1", "127.0.0.1")]
    [InlineData("::1", "::1")]
    [InlineData("10.0.0.0/8", "10.1.2.3")]
    public async Task WhitelistedAddresses_AreExempt(string entry, string client)
    {
        using var node = Node(settings: ("IpRateLimiting:IpWhitelist:0", entry));

        for (var i = 0; i < 4; i++)
        {
            using var response = await SendOneAsync(node, "POST", SendOtp, client);
            Assert.Equal(400, (int)response.StatusCode);
        }
    }

    [Fact]
    public Task TwoNodes_ShareTheLimits()
    {
        var shared = OtpServiceTests.NewCounter();
        return AssertSharedAsync(() => Node(services => services.AddSingleton(shared)));
    }

    [RedisFact]
    public Task TwoNodes_ShareTheLimitsThroughRedis()
        => AssertSharedAsync(() => Node(
            services => services.AddSingleton<IAttemptCounter, RedisAttemptCounter>(),
            ("ConnectionStrings:RedisConnection", RedisFactAttribute.ConnectionString!)));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WithoutRedis_EachNodeCountsAlone(bool hangs)
    {
        var broken = new Mock<IAttemptCounter>();
        broken.Setup(c => c.IncrementAsync(It.IsAny<string>(), It.IsAny<TimeSpan>())).Returns(hangs
            ? new TaskCompletionSource<long>().Task
            : Task.FromException<long>(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down")));
        using var node = Node(services => services.AddSingleton(broken.Object));

        await ExpectAsync(node, "POST", SendOtp, 400, 400, 400, 429);
        // Only the first request waits for Redis.
        broken.Verify(c => c.IncrementAsync(It.IsAny<string>(), It.IsAny<TimeSpan>()), Times.Once);
    }

    [Theory]
    [InlineData("IpRateLimiting:GeneralRules:0:Endpoint", "*:/api/*")]
    [InlineData("IpRateLimiting:GeneralRules:0:Endpoint", "/api/auth/login")]
    [InlineData("IpRateLimiting:GeneralRules:0:Period", "1")]
    [InlineData("IpRateLimiting:GeneralRules:0:Period", "0m")]
    [InlineData("IpRateLimiting:GeneralRules:1:Limit", "abc")]
    [InlineData("IpRateLimiting:GeneralRules:1:Limit", "")]
    [InlineData("IpRateLimiting:GeneralRules:1:Limit", "3.0")]
    [InlineData("IpRateLimiting:GeneralRules:1:Limit", "-1")]
    [InlineData("IpRateLimiting:GeneralRules:1:Limit", "99999999999999999999")]
    [InlineData("IpRateLimiting:EndpointWhitelist:0", "get:health")]
    [InlineData("IpRateLimiting:IpWhitelist:0", "10.0.0.0-10.0.0.9")]
    [InlineData("IpRateLimiting:IpWhitelist:0", "::ffff:10.0.0.0/104")]
    public void UnsupportedSettings_StopTheStart(string key, string value)
    {
        using var node = Node(settings: (key, value));

        var error = Assert.Throws<InvalidOperationException>(() => node.CreateClient());

        Assert.Contains($"'{value}'", error.Message);
    }

    private async Task AssertSharedAsync(Func<WebApplicationFactory<Program>> newNode)
    {
        using var nodeA = newNode();
        using var nodeB = newNode();

        await ExpectAsync(nodeA, "POST", SendOtp, 400, 400);
        await ExpectAsync(nodeB, "POST", SendOtp, 400, 429);
        await ExpectAsync(nodeA, "POST", SendOtp, 429);
    }

    private WebApplicationFactory<Program> Node(
        Action<IServiceCollection>? configure = null, params (string Key, string Value)[] settings)
        => factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("IpRateLimiting:EnableInTesting", "true");
            builder.UseSetting("ConnectionStrings:RedisConnection", "");
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IStartupFilter, ClientIpRateLimitTests.PeerAddressFilter>();
                configure?.Invoke(services);
            });
        });

    private async Task ExpectAsync(WebApplicationFactory<Program> node, string method, string path, params int[] statuses)
        => Assert.Equal(statuses, await SendAsync(node, method, path, statuses.Length));

    private async Task<int[]> SendAsync(WebApplicationFactory<Program> node, string method, string path, int count)
    {
        var statuses = new int[count];
        for (var i = 0; i < count; i++)
        {
            using var response = await SendOneAsync(node, method, path, _client);
            statuses[i] = (int)response.StatusCode;
        }

        return statuses;
    }

    // An invalid body gives 400 without sending an email.
    private static async Task<HttpResponseMessage> SendOneAsync(
        WebApplicationFactory<Program> node, string method, string path, string peer)
    {
        using var client = node.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        request.Headers.Add(ClientIpRateLimitTests.PeerHeader, peer);
        if (method == "POST")
        {
            request.Content = JsonContent.Create(new { email = "invalid" });
        }

        return await client.SendAsync(request);
    }
}
