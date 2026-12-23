using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MessagingApp.Api.Services;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MessagingApp.Tests.Integration;

[Collection(IntegrationCollection.Name)]
public class AuthFlowIntegrationTests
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

    // D-44: a thief rotated the stolen cookie, so only a token the owner never saw is active.
    [Theory]
    [InlineData("login")]
    [InlineData("register")] // a new account in the same browser
    public async Task SignIn_WithAnOldCookie_EndsThatSessionOnly(string endpoint)
    {
        var email = NewEmail();
        var oldCookie = await SignInAsync("register", email);
        var otherDevice = await SignInAsync("login", email);
        var stolen = RefreshCookie(await PostAsync("refresh-token", oldCookie));

        var newCookie = await SignInAsync(endpoint, endpoint == "login" ? email : NewEmail(), oldCookie);

        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync("refresh-token", stolen)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync("refresh-token", newCookie)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync("refresh-token", otherDevice)).StatusCode);
    }

    [Theory]
    [InlineData("login", HttpStatusCode.Unauthorized)]
    [InlineData("register", HttpStatusCode.BadRequest)]
    public async Task FailedSignIn_KeepsTheOldSession(string endpoint, HttpStatusCode expected)
    {
        var email = NewEmail();
        var cookie = await SignInAsync("register", email);

        // No code was requested, so every code is wrong.
        var failed = await PostAsync(endpoint, cookie, new { email, otp = "000000", displayName = "Session User" });

        Assert.Equal(expected, failed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync("refresh-token", cookie)).StatusCode);
    }

    [Fact]
    public async Task Login_WithAnUnknownCookie_Works()
    {
        var email = NewEmail();
        await SignInAsync("register", email);

        var cookie = await SignInAsync("login", email, "refreshToken=unknown");

        Assert.Equal(HttpStatusCode.OK, (await PostAsync("refresh-token", cookie)).StatusCode);
    }

    private static string NewEmail() => $"session-{Guid.NewGuid():N}@example.com";

    // Takes the code from the service, because send-otp allows one email per minute.
    private async Task<string> SignInAsync(string endpoint, string email, string? cookie = null)
    {
        using var scope = _factory.Services.CreateScope();
        var otp = await scope.ServiceProvider.GetRequiredService<IOtpService>().GenerateOtpAsync(email);
        return RefreshCookie(await PostAsync(endpoint, cookie, new { email, otp, displayName = "Session User" }));
    }

    private async Task<HttpResponseMessage> PostAsync(string endpoint, string? cookie, object? body = null)
    {
        using var client = _factory.CreateClient(new() { HandleCookies = false });
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/auth/{endpoint}");
        request.Content = body == null ? null : JsonContent.Create(body);
        if (cookie != null)
        {
            request.Headers.Add("Cookie", cookie);
        }

        return await client.SendAsync(request);
    }

    // Returns "name=value" for the next request.
    private static string RefreshCookie(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return Assert.Single(response.Headers.GetValues("Set-Cookie")).Split("; ")[0];
    }
}
