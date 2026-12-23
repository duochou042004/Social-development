using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MessagingApp.Tests.Integration;

// T3.9, F-11: the original scheme behind a TLS-terminating proxy decides the refresh cookie
// flags, HSTS and the HTTPS redirect. Every request reaches the API over plain HTTP.
[Collection(IntegrationCollection.Name)]
public class EdgeSecurityIntegrationTests
{
    private const string Proxy = "10.1.2.3";
    private const string UntrustedPeer = "203.0.113.10";

    private readonly ApiWebApplicationFactory _factory;

    public EdgeSecurityIntegrationTests(ApiWebApplicationFactory factory) => _factory = factory;

    [Theory]
    [InlineData(Proxy, "https", true)]
    [InlineData(Proxy, "http", false)]
    [InlineData(Proxy, "https, http", false)] // The value the nearest proxy added wins.
    [InlineData(Proxy, null, false)]
    [InlineData(UntrustedPeer, "https", false)]
    public async Task RefreshCookie_FollowsTheSchemeOfATrustedProxyOnly(string peer, string? proto, bool secure)
    {
        using var host = CreateHost();
        using var client = CreateClient(host, peer, proto);
        var email = $"edge-{Guid.NewGuid():N}@example.com";

        await client.PostAsJsonAsync("/api/auth/send-otp", new { email });
        var register = await client.PostAsJsonAsync("/api/auth/register",
            new { email, otp = _factory.Email.LastOtpFor(email), displayName = "Edge User" });
        var cookie = AssertRefreshCookie(register, secure);

        using var refreshRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh-token");
        refreshRequest.Headers.Add("Cookie", cookie);
        cookie = AssertRefreshCookie(await client.SendAsync(refreshRequest), secure);

        using var logoutRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        logoutRequest.Headers.Add("Cookie", cookie);
        AssertRefreshCookie(await client.SendAsync(logoutRequest), secure);
    }

    [Theory]
    [InlineData(Proxy, "https", true)]
    [InlineData(Proxy, "http", false)]
    [InlineData(UntrustedPeer, "https", false)]
    public async Task Hsts_IsSentOnlyForHttpsThroughATrustedProxy(string peer, string proto, bool sent)
    {
        using var host = CreateHost();
        using var client = CreateClient(host, peer, proto);

        using var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(sent, response.Headers.Contains("Strict-Transport-Security"));
    }

    [Theory]
    [InlineData(Proxy, "https", HttpStatusCode.OK)]
    [InlineData(Proxy, "http", HttpStatusCode.TemporaryRedirect)]
    [InlineData(UntrustedPeer, "https", HttpStatusCode.TemporaryRedirect)]
    public async Task HttpsRedirect_DoesNotLoopBehindATrustedProxy(string peer, string proto, HttpStatusCode expected)
    {
        using var host = CreateHost(httpsPort: "443");
        using var client = CreateClient(host, peer, proto);

        using var response = await client.GetAsync("/health");

        Assert.Equal(expected, response.StatusCode);
    }

    private WebApplicationFactory<Program> CreateHost(string httpsPort = "")
        => _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Deployment:TrustedProxies", "10.0.0.0/8");
            builder.UseSetting("ConnectionStrings:RedisConnection", "");
            builder.UseSetting("https_port", httpsPort);
            builder.ConfigureTestServices(services =>
                services.AddSingleton<IStartupFilter, ClientIpRateLimitTests.PeerAddressFilter>());
        });

    // HSTS is never sent for localhost, so the client uses a public host name.
    private static HttpClient CreateClient(WebApplicationFactory<Program> host, string peer, string? proto)
    {
        var client = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://api.example.test"),
            AllowAutoRedirect = false,
            HandleCookies = false,
        });
        client.DefaultRequestHeaders.Add(ClientIpRateLimitTests.PeerHeader, peer);
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.7");
        if (proto != null)
        {
            client.DefaultRequestHeaders.Add("X-Forwarded-Proto", proto);
        }

        return client;
    }

    // Returns "name=value" for the next request.
    private static string AssertRefreshCookie(HttpResponseMessage response, bool secure)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var parts = Assert.Single(response.Headers.GetValues("Set-Cookie")).Split("; ");
        Assert.Contains("httponly", parts);
        Assert.Contains(secure ? "samesite=none" : "samesite=lax", parts);
        Assert.Equal(secure, parts.Contains("secure"));
        return parts[0];
    }
}
