using System.Collections.Concurrent;
using MessagingApp.Api.Services;

namespace MessagingApp.Tests.Integration;

// Captures OTP codes so integration tests can complete the auth flow without a
// real email provider.
public class FakeEmailSender : IEmailSender
{
    private readonly ConcurrentDictionary<string, string> _otps = new(StringComparer.OrdinalIgnoreCase);

    public string? LastOtpFor(string email) => _otps.TryGetValue(email, out var v) ? v : null;

    public Task<bool> SendOtpEmailAsync(string toEmail, string otp)
    {
        _otps[toEmail] = otp;
        return Task.FromResult(true);
    }

    public Task<bool> SendNotificationEmailAsync(string toEmail, string title, string body)
        => Task.FromResult(true);
}
