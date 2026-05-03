namespace MessagingApp.Api.Services;

public interface IOtpService
{
    Task<string> GenerateOtpAsync(string phoneNumber);
    Task<bool> ValidateOtpAsync(string phoneNumber, string otp);
    Task<bool> SendOtpAsync(string phoneNumber, string otp);
}

public class OtpService : IOtpService
{
    private readonly ILogger<OtpService> _logger;
    private readonly Dictionary<string, (string Otp, DateTime ExpiresAt)> _otpStore = new();
    private const int OTP_EXPIRY_MINUTES = 5;

    public OtpService(ILogger<OtpService> logger)
    {
        _logger = logger;
    }

    public Task<string> GenerateOtpAsync(string phoneNumber)
    {
        // Generate 6-digit OTP
        var random = new Random();
        var otp = random.Next(100000, 999999).ToString();

        // Store OTP with expiration
        _otpStore[phoneNumber] = (otp, DateTime.UtcNow.AddMinutes(OTP_EXPIRY_MINUTES));

        _logger.LogInformation("Generated OTP for {PhoneNumber}: {Otp}", phoneNumber, otp);

        return Task.FromResult(otp);
    }

    public Task<bool> ValidateOtpAsync(string phoneNumber, string otp)
    {
        if (!_otpStore.ContainsKey(phoneNumber))
        {
            _logger.LogWarning("No OTP found for {PhoneNumber}", phoneNumber);
            return Task.FromResult(false);
        }

        var (storedOtp, expiresAt) = _otpStore[phoneNumber];

        if (DateTime.UtcNow > expiresAt)
        {
            _logger.LogWarning("OTP expired for {PhoneNumber}", phoneNumber);
            _otpStore.Remove(phoneNumber);
            return Task.FromResult(false);
        }

        if (storedOtp != otp)
        {
            _logger.LogWarning("Invalid OTP for {PhoneNumber}", phoneNumber);
            return Task.FromResult(false);
        }

        // Remove OTP after successful validation
        _otpStore.Remove(phoneNumber);
        _logger.LogInformation("OTP validated successfully for {PhoneNumber}", phoneNumber);

        return Task.FromResult(true);
    }

    public Task<bool> SendOtpAsync(string phoneNumber, string otp)
    {
        // Mock SMS sending for MVP
        // In production, integrate with SMS provider (Twilio, AWS SNS, etc.)
        _logger.LogInformation("SMS: Sending OTP {Otp} to {PhoneNumber}", otp, phoneNumber);
        
        // Simulate successful send
        return Task.FromResult(true);
    }
}
