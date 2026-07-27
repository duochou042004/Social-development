using Xunit;

namespace MessagingApp.Tests.Integration;

[Collection("Integration")]
public class CorsConfigurationIntegrationTests
{
    private readonly ApiWebApplicationFactory _factory;

    public CorsConfigurationIntegrationTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Preflight_AllowsConfiguredCredentialedOrigin()
    {
        using var client = _factory.CreateClient();
        using var request = CreatePreflight("http://localhost:5173");

        using var response = await client.SendAsync(request);

        Assert.Equal(System.Net.HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(
            "http://localhost:5173",
            Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Equal(
            "true",
            Assert.Single(response.Headers.GetValues("Access-Control-Allow-Credentials")));
    }

    [Fact]
    public async Task Preflight_DoesNotAllowUnknownOrigin()
    {
        using var client = _factory.CreateClient();
        using var request = CreatePreflight("https://attacker.example.test");

        using var response = await client.SendAsync(request);

        Assert.Equal(System.Net.HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
    }

    private static HttpRequestMessage CreatePreflight(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/auth/send-otp");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type");
        return request;
    }
}
