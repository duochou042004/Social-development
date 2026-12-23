using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using MessagingApp.Api.DTOs;

namespace MessagingApp.Api.Services;

// Superseded: another request rotated the token a moment ago, so the client may already hold the new cookie.
public record RefreshResult(AuthResponse? Response, bool Superseded = false);

public interface IAuthService
{
    Task<AuthResponse?> RegisterAsync(RegisterRequest request);
    Task<AuthResponse?> LoginAsync(LoginRequest request);
    Task<RefreshResult> RefreshTokenAsync(string refreshToken);
    Task<bool> RevokeRefreshTokenAsync(string refreshToken);
}

public class AuthService : IAuthService
{
    // Two tabs can send the same cookie at the same moment; a second use this soon is not a replay.
    private static readonly TimeSpan RotationGrace = TimeSpan.FromSeconds(10);

    private readonly MessagingDbContext _dbContext;
    private readonly IJwtService _jwtService;
    private readonly IOtpService _otpService;
    private readonly ILogger<AuthService> _logger;
    private readonly JwtSettings _jwtSettings;

    public AuthService(
        MessagingDbContext dbContext,
        IJwtService jwtService,
        IOtpService otpService,
        ILogger<AuthService> logger,
        Microsoft.Extensions.Options.IOptions<JwtSettings> jwtSettings)
    {
        _dbContext = dbContext;
        _jwtService = jwtService;
        _otpService = otpService;
        _logger = logger;
        _jwtSettings = jwtSettings.Value;
    }

    public async Task<AuthResponse?> RegisterAsync(RegisterRequest request)
    {
        var email = NormalizeEmail(request.Email);

        // Validate OTP
        var isOtpValid = await _otpService.ValidateOtpAsync(email, request.Otp);
        if (!isOtpValid)
        {
            _logger.LogWarning("Registration failed: Invalid OTP for {Email}", email);
            return null;
        }

        // Check if user already exists
        var existingUser = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Email == email);

        if (existingUser != null)
        {
            _logger.LogWarning("Registration failed: User already exists with {Email}", email);
            return null;
        }

        // Create new user. Phone is no longer collected at registration; email is the
        // authentication identifier.
        var user = new User
        {
            Email = email,
            DisplayName = request.DisplayName,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("User registered successfully: {UserId}", user.Id);

        // Generate tokens
        return await GenerateAuthResponseAsync(user);
    }

    public async Task<AuthResponse?> LoginAsync(LoginRequest request)
    {
        var email = NormalizeEmail(request.Email);

        // Validate OTP
        var isOtpValid = await _otpService.ValidateOtpAsync(email, request.Otp);
        if (!isOtpValid)
        {
            _logger.LogWarning("Login failed: Invalid OTP for {Email}", email);
            return null;
        }

        // Find user
        var user = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Email == email);

        if (user == null)
        {
            _logger.LogWarning("Login failed: User not found with {Email}", email);
            return null;
        }

        // Update last seen
        user.LastSeenAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("User logged in successfully: {UserId}", user.Id);

        // Generate tokens
        return await GenerateAuthResponseAsync(user);
    }

    public async Task<RefreshResult> RefreshTokenAsync(string refreshToken)
    {
        var digest = Digest(refreshToken);
        var storedToken = await _dbContext.RefreshTokens
            .Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.Token == digest);

        if (storedToken is { IsRevoked: true, RotatedAt: not null })
        {
            if (storedToken.RotatedAt > DateTime.UtcNow - RotationGrace)
            {
                return new RefreshResult(null, Superseded: true);
            }

            _logger.LogWarning(
                "Rotated refresh token used again; revoking family {FamilyId} of user {UserId}",
                storedToken.FamilyId, storedToken.UserId);
            await RevokeFamilyAsync(storedToken.FamilyId);
            return new RefreshResult(null);
        }

        if (storedToken == null || storedToken.IsRevoked || storedToken.ExpiresAt < DateTime.UtcNow)
        {
            _logger.LogWarning("Refresh token invalid or expired");
            return new RefreshResult(null);
        }

        // Saved together with the new token. IsRevoked is a concurrency token, so only one of
        // several requests with the same token can save.
        storedToken.IsRevoked = true;
        storedToken.RotatedAt = DateTime.UtcNow;

        try
        {
            return new RefreshResult(await GenerateAuthResponseAsync(storedToken.User, storedToken.FamilyId));
        }
        catch (DbUpdateConcurrencyException)
        {
            return new RefreshResult(null, Superseded: true);
        }
    }

    public async Task<bool> RevokeRefreshTokenAsync(string refreshToken)
    {
        var digest = Digest(refreshToken);
        var storedToken = await _dbContext.RefreshTokens
            .AsNoTracking()
            .FirstOrDefaultAsync(rt => rt.Token == digest);

        if (storedToken == null)
        {
            return false;
        }

        await RevokeFamilyAsync(storedToken.FamilyId);
        return true;
    }

    private async Task RevokeFamilyAsync(Guid familyId)
    {
        var active = _dbContext.RefreshTokens.Where(rt => rt.FamilyId == familyId && !rt.IsRevoked);

        if (_dbContext.Database.IsRelational())
        {
            // The update waits for a rotation in progress but can miss the token it adds, so look again.
            do
            {
                await active.ExecuteUpdateAsync(setters => setters.SetProperty(rt => rt.IsRevoked, true));
            }
            while (await active.AnyAsync());
            return;
        }

        // The in-memory provider used by the tests does not support ExecuteUpdate.
        foreach (var token in await active.ToListAsync())
        {
            token.IsRevoked = true;
        }

        await _dbContext.SaveChangesAsync();
    }

    // A plain digest is enough: the token is 64 random bytes, so it cannot be guessed from it.
    // The migration HashRefreshTokens computes the same value in SQL.
    private static string Digest(string refreshToken)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));

    private async Task<AuthResponse> GenerateAuthResponseAsync(User user, Guid? familyId = null)
    {
        var accessToken = _jwtService.GenerateAccessToken(user);
        var refreshToken = _jwtService.GenerateRefreshToken();

        // Store refresh token
        var refreshTokenEntity = new RefreshToken
        {
            UserId = user.Id,
            Token = Digest(refreshToken),
            FamilyId = familyId ?? Guid.NewGuid(),
            ExpiresAt = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpiryDays),
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.RefreshTokens.Add(refreshTokenEntity);
        await _dbContext.SaveChangesAsync();

        return new AuthResponse
        {
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            ExpiresAt = DateTime.UtcNow.AddMinutes(_jwtSettings.ExpiryMinutes),
            User = new UserDto
            {
                Id = user.Id,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                DisplayName = user.DisplayName,
                AvatarUrl = user.AvatarUrl,
                CreatedAt = user.CreatedAt,
                LastSeenAt = user.LastSeenAt
            }
        };
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
