using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MessagingApp.Tests.Integration;

// T3.6 part (a), F-03: which client address the per-IP limits count, through the real
// pipeline and the shipped appsettings.json (send-otp: 3 per 5 minutes).
[Collection(IntegrationCollection.Name)]
public class ClientIpRateLimitTests
{
    internal const string PeerHeader = "Test-Peer";
    private const string Peer = "203.0.113.10";
    private const string Proxy = "10.1.2.3";

    private readonly ApiWebApplicationFactory _factory;

    public ClientIpRateLimitTests(ApiWebApplicationFactory factory) => _factory = factory;

    [Theory]
    [InlineData("X-Real-IP", "")]
    [InlineData("X-Forwarded-For", "")]
    [InlineData("X-Real-IP", "10.0.0.0/8")]
    [InlineData("X-Forwarded-For", "10.0.0.0/8")]
    public async Task HeaderFromAnUntrustedPeer_DoesNotChangeTheClient(string header, string trustedProxies)
    {
        using var host = CreateHost(trustedProxies);

        var statuses = await SendAsync(host, 4, i => (Peer, header, $"198.51.100.{i}"));

        Assert.Equal([400, 400, 400, 429], statuses);
    }

    [Theory]
    [InlineData("10.0.0.0/8")]
    [InlineData("192.0.2.1; 10.1.2.3")]
    public async Task ForwardedForFromATrustedProxy_IdentifiesTheClient(string trustedProxies)
    {
        using var host = CreateHost(trustedProxies);

        var distinct = await SendAsync(host, 4, i => (Proxy, "X-Forwarded-For", $"198.51.100.{i}"));
        // The client controls the left part; only the address the proxy appended counts.
        var spoofed = await SendAsync(host, 4, i => (Proxy, "X-Forwarded-For", $"192.0.2.{i + 50}, 198.51.100.99"));

        Assert.Equal([400, 400, 400, 400], distinct);
        Assert.Equal([400, 400, 400, 429], spoofed);
    }

    private WebApplicationFactory<Program> CreateHost(string trustedProxies)
        => _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("IpRateLimiting:EnableInTesting", "true");
            builder.UseSetting("Deployment:TrustedProxies", trustedProxies);
            builder.UseSetting("ConnectionStrings:RedisConnection", "");
            builder.ConfigureTestServices(services => services.AddSingleton<IStartupFilter, PeerAddressFilter>());
        });

    // An invalid address gives 400 without sending an email.
    private static async Task<int[]> SendAsync(
        WebApplicationFactory<Program> host, int count, Func<int, (string Peer, string Header, string Value)> next)
    {
        using var client = host.CreateClient();
        var statuses = new int[count];
        for (var i = 0; i < count; i++)
        {
            var (peer, header, value) = next(i);
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/send-otp")
            {
                Content = JsonContent.Create(new { email = "invalid" }),
            };
            request.Headers.Add(PeerHeader, peer);
            request.Headers.Add(header, value);
            using var response = await client.SendAsync(request);
            statuses[i] = (int)response.StatusCode;
        }

        return statuses;
    }

    // TestServer has no socket, so the peer address comes from a test header.
    internal sealed class PeerAddressFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse(context.Request.Headers[PeerHeader].ToString());
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
