using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Distributed;

namespace MessagingApp.Api.Services;

public interface IOtpService
{
    // Identifier is the email address the OTP was issued for.
    Task<string> GenerateOtpAsync(string identifier);
    Task<bool> ValidateOtpAsync(string identifier, string otp);
}

public class OtpService : IOtpService
{
    private readonly IDistributedCache _cache;
    private readonly ILogger<OtpService> _logger;
    private const int OTP_EXPIRY_MINUTES = 5;

    // Backed by IDistributedCache: Redis when configured (works across API
    // instances), or an in-memory distributed cache for single-instance/dev.
    public OtpService(IDistributedCache cache, ILogger<OtpService> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    // internal so non-production test-support code (TestingSupportController) can
    // read the same cache entry using the exact same key normalization, keeping a
    // single source of truth for the OTP key format. Behavior is unchanged.
    internal static string CacheKey(string identifier) => $"otp:{identifier.Trim().ToLowerInvariant()}";

    public async Task<string> GenerateOtpAsync(string identifier)
    {
        // Cryptographically secure 6-digit code (000000-999999).
        var otp = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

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

        // Constant-time comparison to avoid leaking the code through timing.
        var matches = CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(stored),
            Encoding.UTF8.GetBytes(otp));

        if (!matches)
        {
            _logger.LogWarning("Invalid OTP for {Identifier}", identifier);
            return false;
        }

        // Single-use: remove after a successful validation.
        await _cache.RemoveAsync(key);
        _logger.LogInformation("OTP validated successfully for {Identifier}", identifier);

        return true;
    }
}
