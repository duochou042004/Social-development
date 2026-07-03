using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace MessagingApp.Api.Services;

public interface IEmailSender
{
    // Returns true when the OTP was accepted for delivery.
    Task<bool> SendOtpEmailAsync(string toEmail, string otp);
}

public class BrevoEmailSender : IEmailSender
{
    private const string BrevoEndpoint = "https://api.brevo.com/v3/smtp/email";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly BrevoSettings _settings;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<BrevoEmailSender> _logger;

    public BrevoEmailSender(
        IHttpClientFactory httpClientFactory,
        IOptions<BrevoSettings> settings,
        IHostEnvironment environment,
        ILogger<BrevoEmailSender> logger)
    {
        _httpClientFactory = httpClientFactory;
        _settings = settings.Value;
        _environment = environment;
        _logger = logger;
    }

    public async Task<bool> SendOtpEmailAsync(string toEmail, string otp)
    {
        // Development convenience: with no Brevo key configured, surface the OTP in the
        // logs so local dev and automated tests work without a real provider. This is
        // strictly gated to the Development environment and is NOT the HTTP-response leak
        // that this fix removes.
        if (string.IsNullOrWhiteSpace(_settings.ApiKey))
        {
            if (_environment.IsDevelopment())
            {
                _logger.LogWarning(
                    "[DEV ONLY] Brevo API key not configured. OTP for {Email} is {Otp}", toEmail, otp);
                return true;
            }

            _logger.LogError("Brevo API key is not configured; cannot send OTP email to {Email}", toEmail);
            return false;
        }

        try
        {
            var payload = new
            {
                sender = new { name = _settings.SenderName, email = _settings.SenderEmail },
                to = new[] { new { email = toEmail } },
                subject = "Your ChatApp verification code",
                htmlContent = BuildHtml(otp)
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, BrevoEndpoint)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
            };
            request.Headers.TryAddWithoutValidation("api-key", _settings.ApiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(15);

            var response = await client.SendAsync(request);
            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("OTP email dispatched to {Email} via Brevo", toEmail);
                return true;
            }

            var body = await response.Content.ReadAsStringAsync();
            _logger.LogError(
                "Brevo rejected the OTP email to {Email}: {Status} {Body}",
                toEmail, (int)response.StatusCode, body);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send OTP email to {Email} via Brevo", toEmail);
            return false;
        }
    }

    private static string BuildHtml(string otp) =>
        $"""
        <div style="font-family: Arial, sans-serif; max-width: 480px; margin: 0 auto;">
          <h2>Verify your account</h2>
          <p>Use the following one-time code to continue. It expires in 5 minutes.</p>
          <p style="font-size: 32px; font-weight: bold; letter-spacing: 6px;">{otp}</p>
          <p style="color: #6b7280;">If you did not request this code, you can ignore this email.</p>
        </div>
        """;
}
