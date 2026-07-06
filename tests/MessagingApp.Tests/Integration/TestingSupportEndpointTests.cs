using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MessagingApp.Tests.Integration;

// Exercises the test-support OTP endpoint through the real API pipeline under the
// Testing environment (the same environment Playwright/E2E will use). Verifies the
// endpoint returns the issued OTP and that reading it does not break the real
// single-use validation.
[Collection(IntegrationCollection.Name)]
public class TestingSupportEndpointTests
{
    private readonly ApiWebApplicationFactory _factory;

    public TestingSupportEndpointTests(ApiWebApplicationFactory factory) => _factory = factory;

    private HttpClient Client() => _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
    {
        HandleCookies = true
    });

    private static async Task<string?> ReadOtp(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("otp").GetString();
    }

    [Fact]
    public async Task LastOtp_AfterSendOtp_ReturnsCodeAndIsStillValidForRegister()
    {
        var client = Client();
        const string email = "e2e-support@example.com";

        var send = await client.PostAsJsonAsync("/api/auth/send-otp", new { email });
        Assert.Equal(HttpStatusCode.OK, send.StatusCode);

        var res = await client.GetAsync($"/api/testing/last-otp?email={Uri.EscapeDataString(email)}");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var otp = await ReadOtp(res);
        Assert.False(string.IsNullOrEmpty(otp));
        // Cross-check against the fake email sender's captured code.
        Assert.Equal(_factory.Email.LastOtpFor(email), otp);

        // The peek must not consume the code: registration with it still succeeds.
        var register = await client.PostAsJsonAsync("/api/auth/register",
            new { email, otp, displayName = "E2E Support User" });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
    }

    [Fact]
    public async Task LastOtp_WhenNoneIssued_ReturnsOkWithNullOtp()
    {
        var res = await Client().GetAsync("/api/testing/last-otp?email=never-issued@example.com");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Null(await ReadOtp(res));
    }

    [Fact]
    public async Task LastOtp_MissingEmail_Returns400()
    {
        var res = await Client().GetAsync("/api/testing/last-otp");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}
