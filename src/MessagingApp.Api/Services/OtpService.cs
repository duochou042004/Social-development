using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace MessagingApp.Api.Services;

public interface IOtpService
{
    // Identifier is the email address the OTP was issued for.
    Task<string> GenerateOtpAsync(string identifier);
    Task<bool> ValidateOtpAsync(string identifier, string otp);
}

public class OtpService : IOtpService
{
    private readonly ILogger<OtpService> _logger;

    // Registered as a singleton, so the store must be safe for concurrent access.
    // In-memory is acceptable for a single instance; a distributed store (Redis)
    // is still recommended before horizontal scaling (see PROJECT_ASSESSMENT P0 3.3).
    private readonly ConcurrentDictionary<string, (string Otp, DateTime ExpiresAt)> _otpStore = new(StringComparer.OrdinalIgnoreCase);
    private const int OTP_EXPIRY_MINUTES = 5;

    public OtpService(ILogger<OtpService> logger)
    {
        _logger = logger;
    }

    public Task<string> GenerateOtpAsync(string identifier)
    {
        // Cryptographically secure 6-digit code (000000-999999).
        var otp = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

        _otpStore[identifier] = (otp, DateTime.UtcNow.AddMinutes(OTP_EXPIRY_MINUTES));

        // Never log the OTP value itself; delivery is handled by the email sender.
        _logger.LogInformation("Generated OTP for {Identifier}", identifier);

        return Task.FromResult(otp);
    }

    public Task<bool> ValidateOtpAsync(string identifier, string otp)
    {
        if (!_otpStore.TryGetValue(identifier, out var entry))
        {
            _logger.LogWarning("No OTP found for {Identifier}", identifier);
            return Task.FromResult(false);
        }

        if (DateTime.UtcNow > entry.ExpiresAt)
        {
            _logger.LogWarning("OTP expired for {Identifier}", identifier);
            _otpStore.TryRemove(identifier, out _);
            return Task.FromResult(false);
        }

        // Constant-time comparison to avoid leaking the code through timing.
        var matches = CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(entry.Otp),
            System.Text.Encoding.UTF8.GetBytes(otp));

        if (!matches)
        {
            _logger.LogWarning("Invalid OTP for {Identifier}", identifier);
            return Task.FromResult(false);
        }

        // Single-use: remove after a successful validation.
        _otpStore.TryRemove(identifier, out _);
        _logger.LogInformation("OTP validated successfully for {Identifier}", identifier);

        return Task.FromResult(true);
    }
}
