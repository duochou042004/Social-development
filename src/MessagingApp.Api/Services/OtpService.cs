using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Distributed;

namespace MessagingApp.Api.Services;

public interface IOtpService
{
    // Identifier is the email address the OTP was issued for.
    Task<string> GenerateOtpAsync(string identifier);
    Task<bool> ValidateOtpAsync(string identifier, string otp);

    // Resend cooldown per identifier: false while an earlier request is still cooling down.
    Task<bool> TryStartSendAsync(string identifier);
    Task CancelSendAsync(string identifier);
    Task<bool> HasActiveOtpAsync(string identifier);
}

public class OtpService : IOtpService
{
    private readonly IDistributedCache _cache;
    private readonly IAttemptCounter _attempts;
    private readonly ILogger<OtpService> _logger;
    private const int OTP_EXPIRY_MINUTES = 5;
    internal const int MaxAttempts = 5;
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);

    // Backed by IDistributedCache: Redis when configured (works across API
    // instances), or an in-memory distributed cache for single-instance/dev.
    public OtpService(IDistributedCache cache, IAttemptCounter attempts, ILogger<OtpService> logger)
    {
        _cache = cache;
        _attempts = attempts;
        _logger = logger;
    }

    // internal so non-production test-support code (TestingSupportController) can
    // read the same cache entry using the exact same key normalization, keeping a
    // single source of truth for the OTP key format. Behavior is unchanged.
    internal static string CacheKey(string identifier) => $"otp:{identifier.Trim().ToLowerInvariant()}";

    private static string AttemptsKey(string identifier) => $"{CacheKey(identifier)}:attempts";
    private static string SendKey(string identifier) => $"{CacheKey(identifier)}:send";

    public async Task<string> GenerateOtpAsync(string identifier)
    {
        // Cryptographically secure 6-digit code (000000-999999).
        var otp = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

        // Each code has its own budget; the resend cooldown limits how often a new one starts.
        await _attempts.ResetAsync(AttemptsKey(identifier));
        await _cache.SetStringAsync(CacheKey(identifier), otp, new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(OTP_EXPIRY_MINUTES)
        });

        // Never log the OTP value itself; delivery is handled by the email sender.
        _logger.LogInformation("Generated OTP for {Identifier}", identifier);

        return otp;
    }

    public async Task<bool> ValidateOtpAsync(string identifier, string otp)
    {
        var key = CacheKey(identifier);
        var stored = await _cache.GetStringAsync(key);

        if (stored is null)
        {
            // Either never issued or already expired (distributed cache drops it).
            _logger.LogWarning("No valid OTP found for {Identifier}", identifier);
            return false;
        }

        // Count before comparing, so parallel guesses cannot exceed the budget. The window
        // starts after the code was issued, so the counter outlives the code.
        var attempt = await _attempts.IncrementAsync(
            AttemptsKey(identifier), TimeSpan.FromMinutes(OTP_EXPIRY_MINUTES));
        if (attempt > MaxAttempts)
        {
            _logger.LogWarning("OTP attempt budget exhausted for {Identifier}", identifier);
            return false;
        }

        // Constant-time comparison to avoid leaking the code through timing.
        var matches = CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(stored),
            Encoding.UTF8.GetBytes(otp));

        if (!matches)
        {
            _logger.LogWarning("Invalid OTP for {Identifier}", identifier);
            if (attempt == MaxAttempts)
            {
                await _cache.RemoveAsync(key);
            }

            return false;
        }

        // Single-use: remove after a successful validation.
        await _cache.RemoveAsync(key);
        await _attempts.ResetAsync(SendKey(identifier));
        _logger.LogInformation("OTP validated successfully for {Identifier}", identifier);

        return true;
    }

    public async Task<bool> TryStartSendAsync(string identifier)
        => await _attempts.IncrementAsync(SendKey(identifier), ResendCooldown) == 1;

    public Task CancelSendAsync(string identifier) => _attempts.ResetAsync(SendKey(identifier));

    public async Task<bool> HasActiveOtpAsync(string identifier)
        => await _cache.GetStringAsync(CacheKey(identifier)) is not null;
}
