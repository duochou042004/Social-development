using MessagingApp.Api.Data;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace MessagingApp.Tests;

public class AuthServiceTests
{
    private static MessagingDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<MessagingDbContext>()
            .UseInMemoryDatabase($"auth-tests-{Guid.NewGuid()}")
            .Options);

    private static (AuthService Auth, OtpService Otp) CreateAuth(MessagingDbContext db)
    {
        var jwtSettings = Options.Create(new JwtSettings
        {
            Secret = "unit-test-secret-key-at-least-32-bytes-long!!",
            Issuer = "MessagingApp",
            Audience = "MessagingAppUsers",
            ExpiryMinutes = 60,
            RefreshTokenExpiryDays = 7
        });

        var jwt = new JwtService(jwtSettings, NullLogger<JwtService>.Instance);
        var otp = new OtpService(new FakeDistributedCache(), OtpServiceTests.NewCounter(), NullLogger<OtpService>.Instance);
        var auth = new AuthService(db, jwt, otp, NullLogger<AuthService>.Instance, jwtSettings);
        return (auth, otp);
    }

    [Fact]
    public async Task Register_WithValidOtp_CreatesUserAndReturnsTokens()
    {
        using var db = CreateDbContext();
        var (auth, otp) = CreateAuth(db);
        const string email = "new@example.com";
        var code = await otp.GenerateOtpAsync(email);

        var result = await auth.RegisterAsync(new RegisterRequest
        {
            Email = email,
            Otp = code,
            DisplayName = "New User"
        });

        Assert.NotNull(result);
        Assert.False(string.IsNullOrWhiteSpace(result!.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(result.RefreshToken));
        Assert.Equal(email, result.User.Email);
        Assert.Equal(1, await db.Users.CountAsync(u => u.Email == email));
    }

    [Fact]
    public async Task Register_NormalizesEmailCasing()
    {
        using var db = CreateDbContext();
        var (auth, otp) = CreateAuth(db);
        var code = await otp.GenerateOtpAsync("Mixed@Example.com");

        var result = await auth.RegisterAsync(new RegisterRequest
        {
            Email = "Mixed@Example.com",
            Otp = code,
            DisplayName = "Mixed"
        });

        Assert.NotNull(result);
        Assert.Equal("mixed@example.com", result!.User.Email);
    }

    [Fact]
    public async Task Register_WithInvalidOtp_ReturnsNull()
    {
        using var db = CreateDbContext();
        var (auth, _) = CreateAuth(db);

        var result = await auth.RegisterAsync(new RegisterRequest
        {
            Email = "nootp@example.com",
            Otp = "123456",
            DisplayName = "No Otp"
        });

        Assert.Null(result);
        Assert.Equal(0, await db.Users.CountAsync());
    }

    [Fact]
    public async Task Register_DuplicateEmail_ReturnsNull()
    {
        using var db = CreateDbContext();
        var (auth, otp) = CreateAuth(db);
        const string email = "dupe@example.com";

        var first = await auth.RegisterAsync(new RegisterRequest
        {
            Email = email,
            Otp = await otp.GenerateOtpAsync(email),
            DisplayName = "First"
        });
        Assert.NotNull(first);

        var second = await auth.RegisterAsync(new RegisterRequest
        {
            Email = email,
            Otp = await otp.GenerateOtpAsync(email),
            DisplayName = "Second"
        });

        Assert.Null(second);
    }

    [Fact]
    public async Task Login_KnownUser_WithValidOtp_Succeeds()
    {
        using var db = CreateDbContext();
        var (auth, otp) = CreateAuth(db);
        const string email = "login@example.com";
        await auth.RegisterAsync(new RegisterRequest
        {
            Email = email,
            Otp = await otp.GenerateOtpAsync(email),
            DisplayName = "Login User"
        });

        var result = await auth.LoginAsync(new LoginRequest
        {
            Email = email,
            Otp = await otp.GenerateOtpAsync(email)
        });

        Assert.NotNull(result);
        Assert.Equal(email, result!.User.Email);
    }

    [Fact]
    public async Task Login_UnknownUser_ReturnsNull()
    {
        using var db = CreateDbContext();
        var (auth, otp) = CreateAuth(db);
        const string email = "ghost@example.com";

        var result = await auth.LoginAsync(new LoginRequest
        {
            Email = email,
            Otp = await otp.GenerateOtpAsync(email)
        });

        Assert.Null(result);
    }
}
