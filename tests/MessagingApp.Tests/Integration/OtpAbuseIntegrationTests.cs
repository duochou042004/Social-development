using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MessagingApp.Tests.Integration;

// T3.6 part (a), F-03: the per-email OTP budget and resend cooldown as a client sees them.
[Collection(IntegrationCollection.Name)]
public class OtpAbuseIntegrationTests
{
    private readonly ApiWebApplicationFactory _factory;

    public OtpAbuseIntegrationTests(ApiWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task WrongCodesOnAnyEndpoint_ShareOneBudget_AndInvalidateTheCode()
    {
        var client = _factory.CreateClient();
        var email = NewEmail();
        (await SendOtpAsync(client, email)).EnsureSuccessStatusCode();
        var code = _factory.Email.LastOtpFor(email)!;
        var wrong = OtpServiceTests.WrongCode(code);

        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await RegisterAsync(client, email, wrong)).StatusCode);
            var login = await client.PostAsJsonAsync("/api/auth/login", new { email = email.ToUpperInvariant(), otp = wrong });
            Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await RegisterAsync(client, email, wrong)).StatusCode);

        // The sixth attempt has the right code and is still refused.
        Assert.Equal(HttpStatusCode.BadRequest, (await RegisterAsync(client, email, code)).StatusCode);

        // No usable code is left and the cooldown still runs, so nothing is sent.
        Assert.Equal(HttpStatusCode.TooManyRequests, (await SendOtpAsync(client, email)).StatusCode);
        Assert.Equal(code, _factory.Email.LastOtpFor(email));
    }

    [Fact]
    public async Task ResendWithinTheCooldown_SendsNothing_AndTheFirstCodeStillWorks()
    {
        var client = _factory.CreateClient();
        var email = NewEmail();
        (await SendOtpAsync(client, email)).EnsureSuccessStatusCode();
        var sent = _factory.Email.OtpEmailsSent;

        var again = await SendOtpAsync(client, email);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(sent, _factory.Email.OtpEmailsSent);
        var code = _factory.Email.LastOtpFor(email)!;
        (await RegisterAsync(client, email, code)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task FailedDelivery_LeavesNoUsableCode_AndKeepsTheCooldown()
    {
        var client = _factory.CreateClient();
        var email = NewEmail();
        _factory.Email.FailFor[email] = true;

        Assert.Equal(HttpStatusCode.BadGateway, (await SendOtpAsync(client, email)).StatusCode);
        var code = _factory.Email.LastOtpFor(email)!;
        var sent = _factory.Email.OtpEmailsSent;

        Assert.Equal(HttpStatusCode.TooManyRequests, (await SendOtpAsync(client, email)).StatusCode);
        Assert.Equal(sent, _factory.Email.OtpEmailsSent);
        Assert.Equal(HttpStatusCode.BadRequest, (await RegisterAsync(client, email, code)).StatusCode);
    }

    [Fact]
    public async Task ThrowingSender_LeavesNoUsableCode_AndKeepsTheCooldown()
    {
        var client = _factory.CreateClient();
        var email = NewEmail();
        _factory.Email.ThrowFor[email] = true;

        Assert.Equal(HttpStatusCode.InternalServerError, (await SendOtpAsync(client, email)).StatusCode);
        var code = _factory.Email.LastOtpFor(email)!;
        var sent = _factory.Email.OtpEmailsSent;

        Assert.Equal(HttpStatusCode.TooManyRequests, (await SendOtpAsync(client, email)).StatusCode);
        Assert.Equal(sent, _factory.Email.OtpEmailsSent);
        Assert.Equal(HttpStatusCode.BadRequest, (await RegisterAsync(client, email, code)).StatusCode);
    }

    // Removed in T3.6 part (d), F-26, D-40.
    [Fact]
    public async Task VerifyOtp_IsGone_AndDoesNotConsumeTheCode()
    {
        var client = _factory.CreateClient();
        var email = NewEmail();
        (await SendOtpAsync(client, email)).EnsureSuccessStatusCode();
        var code = _factory.Email.LastOtpFor(email)!;

        var response = await client.PostAsJsonAsync("/api/auth/verify-otp", new { email, otp = code });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        (await RegisterAsync(client, email, code)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task AfterASuccessfulCode_ANewOneCanBeRequestedAtOnce()
    {
        var client = _factory.CreateClient();
        var email = NewEmail();
        (await SendOtpAsync(client, email)).EnsureSuccessStatusCode();
        (await RegisterAsync(client, email, _factory.Email.LastOtpFor(email)!)).EnsureSuccessStatusCode();
        var sent = _factory.Email.OtpEmailsSent;

        (await SendOtpAsync(client, email)).EnsureSuccessStatusCode();

        Assert.Equal(sent + 1, _factory.Email.OtpEmailsSent);
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, otp = _factory.Email.LastOtpFor(email) });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    // The answers to a repeated request must not tell whether an account exists.
    [Fact]
    public async Task ResendAnswer_IsTheSameForKnownAndUnknownEmails()
    {
        var client = _factory.CreateClient();
        var known = NewEmail();
        (await SendOtpAsync(client, known)).EnsureSuccessStatusCode();
        (await RegisterAsync(client, known, _factory.Email.LastOtpFor(known)!)).EnsureSuccessStatusCode();
        var unknown = NewEmail();

        var answers = new List<string>();
        foreach (var email in new[] { known, unknown })
        {
            for (var i = 0; i < 2; i++)
            {
                var response = await SendOtpAsync(client, email);
                var body = await response.Content.ReadFromJsonAsync<JsonElement>();
                answers.Add($"{(int)response.StatusCode} {body}");
            }
        }

        Assert.Equal(answers[..2], answers[2..]);
    }

    private static string NewEmail() => $"otp-abuse-{Guid.NewGuid():N}@example.com";

    private static Task<HttpResponseMessage> SendOtpAsync(HttpClient client, string email)
        => client.PostAsJsonAsync("/api/auth/send-otp", new { email });

    private static Task<HttpResponseMessage> RegisterAsync(HttpClient client, string email, string otp)
        => client.PostAsJsonAsync("/api/auth/register", new { email, otp, displayName = "Abuse Test" });
}
