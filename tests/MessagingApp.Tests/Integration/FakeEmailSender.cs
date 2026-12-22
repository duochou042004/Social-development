using System.Collections.Concurrent;
using MessagingApp.Api.Services;

namespace MessagingApp.Tests.Integration;

// Captures OTP codes so integration tests can complete the auth flow without a
// real email provider.
public class FakeEmailSender : IEmailSender
{
    private readonly ConcurrentDictionary<string, string> _otps = new(StringComparer.OrdinalIgnoreCase);

    private int _otpEmailsSent;

    public int OtpEmailsSent => _otpEmailsSent;

    // Delivery to these addresses fails; the code is still captured.
    public ConcurrentDictionary<string, bool> FailFor { get; } = new(StringComparer.OrdinalIgnoreCase);

    // Sending to these addresses throws, like a timeout; the code is still captured.
    public ConcurrentDictionary<string, bool> ThrowFor { get; } = new(StringComparer.OrdinalIgnoreCase);

    public string? LastOtpFor(string email) => _otps.TryGetValue(email, out var v) ? v : null;

    public Task<bool> SendOtpEmailAsync(string toEmail, string otp)
    {
        _otps[toEmail] = otp;
        Interlocked.Increment(ref _otpEmailsSent);
        if (ThrowFor.ContainsKey(toEmail))
        {
            throw new HttpRequestException("Simulated email provider failure");
        }

        return Task.FromResult(!FailFor.ContainsKey(toEmail));
    }

    public Task<bool> SendNotificationEmailAsync(string toEmail, string title, string body)
        => Task.FromResult(true);
}
