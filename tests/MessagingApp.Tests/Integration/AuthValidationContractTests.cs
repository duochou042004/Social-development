using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MessagingApp.Tests.Integration;

// Pins the 400 response of the auth endpoints for invalid input (T2.3): status, media type,
// ProblemDetails fields and every error key and message. Recorded against the previous
// FluentValidation.AspNetCore auto-validation, so explicit validation must match it exactly.
[Collection(IntegrationCollection.Name)]
public class AuthValidationContractTests
{
    private readonly ApiWebApplicationFactory _factory;

    public AuthValidationContractTests(ApiWebApplicationFactory factory) => _factory = factory;

    private static readonly string LongEmail = new string('a', 251) + "@x.com"; // 257 characters

    public static TheoryData<string, object, string> Cases => new()
    {
        { "send-otp", new { email = "" },
            "Email=['Email' must not be empty.|'Email' is not a valid email address.]" },
        { "send-otp", new { email = "not-an-email" },
            "Email=['Email' is not a valid email address.]" },
        { "send-otp", new { email = LongEmail },
            "Email=[The length of 'Email' must be 256 characters or fewer. You entered 257 characters.]" },
        { "verify-otp", new { email = "user@example.com", otp = "12" },
            "Otp=['Otp' must be 6 characters in length. You entered 2 characters.]" },
        { "register", new { email = "not-an-email", otp = "1", displayName = "" },
            "DisplayName=['Display Name' must not be empty.|'Display Name' must be between 2 and 100 characters. You entered 0 characters.];" +
            "Email=['Email' is not a valid email address.];" +
            "Otp=['Otp' must be 6 characters in length. You entered 1 characters.]" },
        { "login", new { email = "", otp = "" },
            "Email=['Email' must not be empty.|'Email' is not a valid email address.];" +
            "Otp=['Otp' must not be empty.|'Otp' must be 6 characters in length. You entered 0 characters.]" },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task InvalidInput_Returns400ValidationProblem(string action, object body, string expectedErrors)
    {
        var res = await _factory.CreateClient().PostAsJsonAsync($"/api/auth/{action}", body);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);

        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        Assert.Equal("https://tools.ietf.org/html/rfc9110#section-15.5.1", root.GetProperty("type").GetString());
        Assert.Equal("One or more validation errors occurred.", root.GetProperty("title").GetString());
        Assert.Equal(400, root.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrEmpty(root.GetProperty("traceId").GetString()));

        var errors = root.GetProperty("errors").EnumerateObject()
            .OrderBy(p => p.Name, StringComparer.Ordinal)
            .Select(p => $"{p.Name}=[{string.Join("|", p.Value.EnumerateArray().Select(m => m.GetString()))}]");
        Assert.Equal(expectedErrors, string.Join(";", errors));
    }

    [Fact]
    public async Task SendOtp_InvalidEmail_SendsNoEmail()
    {
        const string email = "invalid-no-send";
        var res = await _factory.CreateClient().PostAsJsonAsync("/api/auth/send-otp", new { email });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Null(_factory.Email.LastOtpFor(email));
    }
}
