using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace MessagingApp.Tests;

// F-10 / T3.7: digests at rest, conditional rotation, families with reuse detection.
public class RefreshTokenTests
{
    private readonly string _databaseName = $"refresh-tests-{Guid.NewGuid()}";
    private readonly User _user = new() { Email = "refresh@example.com", DisplayName = "Refresh" };

    private MessagingDbContext Db(params IInterceptor[] interceptors)
        => new(new DbContextOptionsBuilder<MessagingDbContext>()
            .UseInMemoryDatabase(_databaseName).AddInterceptors(interceptors).Options);

    internal static AuthService Auth(MessagingDbContext db)
    {
        var settings = Options.Create(new JwtSettings
        {
            Secret = "unit-test-secret-key-at-least-32-bytes-long!!",
            Issuer = "MessagingApp",
            Audience = "MessagingAppUsers",
            ExpiryMinutes = 60,
            RefreshTokenExpiryDays = 7
        });
        var otp = new Mock<IOtpService>();
        otp.Setup(o => o.ValidateOtpAsync(It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(true);
        return new AuthService(db, new JwtService(settings, NullLogger<JwtService>.Instance), otp.Object,
            NullLogger<AuthService>.Instance, settings);
    }

    private async Task<string> LoginAsync()
    {
        using var db = Db();
        if (!await db.Users.AnyAsync())
        {
            db.Users.Add(_user);
            await db.SaveChangesAsync();
        }

        return (await Auth(db).LoginAsync(new() { Email = _user.Email!, Otp = "123456" }))!.RefreshToken;
    }

    private async Task<RefreshResult> RefreshAsync(string token)
    {
        using var db = Db();
        return await Auth(db).RefreshTokenAsync(token);
    }

    // Moves every rotation out of the period in which a second use is taken for another tab.
    private async Task AgeRotationsAsync()
    {
        using var db = Db();
        foreach (var row in await db.RefreshTokens.Where(t => t.RotatedAt != null).ToListAsync())
        {
            row.RotatedAt = row.RotatedAt!.Value.AddMinutes(-1);
        }

        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task StoredValue_IsTheDigest_AndIsNotAccepted()
    {
        var token = await LoginAsync();

        using var db = Db();
        var stored = (await db.RefreshTokens.SingleAsync()).Token;

        Assert.Matches("^[0-9A-F]{64}$", stored);
        Assert.Null((await RefreshAsync(stored)).Response);
        Assert.NotNull((await RefreshAsync(token)).Response);
    }

    [Fact]
    public async Task ASecondRefreshBetweenReadAndSave_GivesOneNewSession()
    {
        var token = await LoginAsync();
        RefreshResult? winner = null;
        using var db = Db(new BeforeFirstSave(async () => winner = await RefreshAsync(token)));

        var loser = await Auth(db).RefreshTokenAsync(token);

        Assert.NotNull(winner!.Response);
        Assert.Null(loser.Response);
        Assert.True(loser.Superseded);
        // EF InMemory has no transactions; RefreshTokenSqlTests checks that the loser stores no row.
        Assert.NotNull((await RefreshAsync(winner.Response!.RefreshToken)).Response);
    }

    [Fact]
    public async Task RotatedTokenUsedAgainAtOnce_IsRefused_ButTheSessionGoesOn()
    {
        var token = await LoginAsync();
        var next = (await RefreshAsync(token)).Response!.RefreshToken;

        var again = await RefreshAsync(token);

        Assert.Null(again.Response);
        Assert.True(again.Superseded);
        Assert.NotNull((await RefreshAsync(next)).Response);
    }

    [Fact]
    public async Task RotatedTokenUsedAgainLater_RevokesItsFamilyOnly()
    {
        var token = await LoginAsync();
        var otherDevice = await LoginAsync();
        var second = (await RefreshAsync(token)).Response!.RefreshToken;
        var third = (await RefreshAsync(second)).Response!.RefreshToken;
        await AgeRotationsAsync();

        var replay = await RefreshAsync(token);

        Assert.Null(replay.Response);
        Assert.False(replay.Superseded);
        Assert.Null((await RefreshAsync(third)).Response);
        Assert.NotNull((await RefreshAsync(otherDevice)).Response);
    }

    [Fact]
    public async Task Logout_RevokesTheFamily_AlsoWithATokenThatWasJustRotated()
    {
        var token = await LoginAsync();
        var next = (await RefreshAsync(token)).Response!.RefreshToken;

        using (var db = Db())
        {
            Assert.True(await Auth(db).RevokeRefreshTokenAsync(token));
            Assert.False(await Auth(db).RevokeRefreshTokenAsync("unknown"));
        }

        var afterLogout = await RefreshAsync(next);
        Assert.Null(afterLogout.Response);
        Assert.False(afterLogout.Superseded);
    }

    [Fact]
    public async Task ExpiredToken_IsRefused()
    {
        var token = await LoginAsync();
        using (var db = Db())
        {
            (await db.RefreshTokens.SingleAsync()).ExpiresAt = DateTime.UtcNow.AddSeconds(-1);
            await db.SaveChangesAsync();
        }

        Assert.Equal(new RefreshResult(null), await RefreshAsync(token));
    }

    private sealed class BeforeFirstSave(Func<Task> action) : SaveChangesInterceptor
    {
        private bool _done;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!_done)
            {
                _done = true;
                await action();
            }

            return result;
        }
    }
}
