using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MessagingApp.Tests.Integration;

public class AuthFlowIntegrationTests : IClassFixture<ApiWebApplicationFactory>
{
    private readonly ApiWebApplicationFactory _factory;

    public AuthFlowIntegrationTests(ApiWebApplicationFactory factory) => _factory = factory;

    private HttpClient Client() => _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
    {
        HandleCookies = true
    });

    [Fact]
    public async Task Health_Liveness_Returns200()
    {
        var res = await Client().GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task Register_ThenAccessProtectedEndpoint_Works()
    {
        var client = Client();
        const string email = "integration-user@example.com";

        var send = await client.PostAsJsonAsync("/api/auth/send-otp", new { email });
        Assert.Equal(HttpStatusCode.OK, send.StatusCode);

        var otp = _factory.Email.LastOtpFor(email);
        Assert.False(string.IsNullOrEmpty(otp));

        var register = await client.PostAsJsonAsync("/api/auth/register",
            new { email, otp, displayName = "Integration User" });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);

        using var doc = JsonDocument.Parse(await register.Content.ReadAsStringAsync());
        var accessToken = doc.RootElement.GetProperty("accessToken").GetString();
        Assert.False(string.IsNullOrEmpty(accessToken));
        // Refresh token must not be in the body (it's an HttpOnly cookie).
        Assert.Equal(string.Empty, doc.RootElement.GetProperty("refreshToken").GetString());

        // The access token authorizes a protected endpoint.
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        var me = await client.GetAsync("/api/users/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithoutToken_Returns401()
    {
        var res = await Client().GetAsync("/api/conversations");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Register_InvalidInput_Returns400ProblemDetails()
    {
        var res = await Client().PostAsJsonAsync("/api/auth/register",
            new { email = "not-an-email", otp = "1", displayName = "" });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var body = await res.Content.ReadAsStringAsync();
        Assert.Contains("\"errors\"", body);
    }

    [Fact]
    public async Task RefreshToken_WithoutCookie_Returns401()
    {
        var res = await Client().PostAsync("/api/auth/refresh-token", null);
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Login_ThenRefresh_ViaCookie_IssuesNewAccessToken()
    {
        var client = Client();
        const string email = "cookie-user@example.com";

        await client.PostAsJsonAsync("/api/auth/send-otp", new { email });
        var otp = _factory.Email.LastOtpFor(email)!;
        await client.PostAsJsonAsync("/api/auth/register",
            new { email, otp, displayName = "Cookie User" });

        // The register response set the refresh cookie on this client's handler.
        var refresh = await client.PostAsync("/api/auth/refresh-token", null);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);

        using var doc = JsonDocument.Parse(await refresh.Content.ReadAsStringAsync());
        Assert.False(string.IsNullOrEmpty(doc.RootElement.GetProperty("accessToken").GetString()));
    }
}
