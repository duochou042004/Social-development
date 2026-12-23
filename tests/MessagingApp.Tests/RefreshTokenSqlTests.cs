using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace MessagingApp.Tests;

// Runs only against a real SQL Server named by MESSAGING_TEST_SQL (the CI backend job sets it to its
// service container); reported as skipped elsewhere.
public sealed class SqlFactAttribute : FactAttribute
{
    public static string? ConnectionString => Environment.GetEnvironmentVariable("MESSAGING_TEST_SQL");

    public SqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            Skip = "Needs SQL Server: set MESSAGING_TEST_SQL (connection string without a database).";
        }
    }
}

// F-10 / T3.7: what EF InMemory cannot show, the migration, real races and the cleanup.
public class RefreshTokenSqlTests : IAsyncLifetime
{
    private const string PreviousMigration = "20260728095858_ReplaceDeviceTokensWithWebPushSubscriptions";
    private readonly string _databaseName = $"test_{Guid.NewGuid():N}";
    private readonly User _user = new() { Email = "sql@example.com", DisplayName = "Sql" };

    // Same provider options as Program.cs.
    private MessagingDbContext Db() => new(new DbContextOptionsBuilder<MessagingDbContext>()
        .UseSqlServer(
            new SqlConnectionStringBuilder(SqlFactAttribute.ConnectionString) { InitialCatalog = _databaseName }.ConnectionString,
            sql => sql.EnableRetryOnFailure(5, TimeSpan.FromSeconds(10), null))
        .Options);

    public Task InitializeAsync() => Task.CompletedTask;

    // Only the database this test created.
    public async Task DisposeAsync()
    {
        if (string.IsNullOrWhiteSpace(SqlFactAttribute.ConnectionString)) return;
        using var db = Db();
        await db.Database.EnsureDeletedAsync();
    }

    private async Task MigrateAsync(string? target = null)
    {
        using var db = Db();
        await db.GetService<IMigrator>().MigrateAsync(target);
    }

    private async Task AddUserAsync()
    {
        using var db = Db();
        db.Users.Add(_user);
        await db.SaveChangesAsync();
    }

    // The insert of the version before T3.7.
    private async Task InsertAsPreviousVersionAsync(string token, bool revoked = false)
    {
        using var db = Db();
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO RefreshTokens (Id, UserId, Token, ExpiresAt, CreatedAt, IsRevoked) VALUES ({Guid.NewGuid()}, {_user.Id}, {token}, {DateTime.UtcNow.AddDays(1)}, {DateTime.UtcNow}, {revoked})");
    }

    private static string RawToken() => Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(64));

    private async Task<string> LoginAsync()
    {
        using var db = Db();
        return (await RefreshTokenTests.Auth(db).LoginAsync(new() { Email = _user.Email!, Otp = "123456" }))!.RefreshToken;
    }

    private async Task<RefreshResult> RefreshAsync(string token)
    {
        using var db = Db();
        return await RefreshTokenTests.Auth(db).RefreshTokenAsync(token);
    }

    private async Task<int> ActiveAsync()
    {
        using var db = Db();
        return await db.RefreshTokens.CountAsync(t => !t.IsRevoked);
    }

    [SqlFact]
    public async Task Migration_ConvertsStoredTokens_AndTheirSessionsGoOn()
    {
        await MigrateAsync(PreviousMigration);
        await AddUserAsync();
        string first = RawToken(), second = RawToken(), revoked = RawToken();
        await InsertAsPreviousVersionAsync(first);
        await InsertAsPreviousVersionAsync(second);
        await InsertAsPreviousVersionAsync(revoked, revoked: true);

        await MigrateAsync();

        using (var db = Db())
        {
            var rows = await db.RefreshTokens.ToListAsync();
            Assert.All(rows, row => Assert.Matches("^[0-9A-F]{64}$", row.Token));
            Assert.Equal(3, rows.Select(row => row.FamilyId).Distinct().Count());
        }

        Assert.NotNull((await RefreshAsync(first)).Response);
        Assert.NotNull((await RefreshAsync(second)).Response);
        Assert.Null((await RefreshAsync(revoked)).Response);
    }

    [SqlFact]
    public async Task PreviousVersion_CanInsertAfterTheMigration_AndDownRevokesEverything()
    {
        await MigrateAsync();
        await AddUserAsync();
        await InsertAsPreviousVersionAsync(RawToken());
        Assert.Equal(1, await ActiveAsync());

        await MigrateAsync(PreviousMigration);

        using var db = Db();
        Assert.Equal(0, await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS Value FROM RefreshTokens WHERE IsRevoked = 0").SingleAsync());
    }

    [SqlFact]
    public async Task SimultaneousRefreshes_GiveOneNewSession()
    {
        await MigrateAsync();
        await AddUserAsync();
        var token = await LoginAsync();

        for (var round = 0; round < 10; round++)
        {
            var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => RefreshAsync(token))));

            var winner = Assert.Single(results, r => r.Response != null);
            Assert.All(results.Where(r => r != winner), r => Assert.True(r.Superseded));
            Assert.Equal(1, await ActiveAsync());
            token = winner.Response!.RefreshToken;
        }
    }

    [SqlFact]
    public async Task LogoutDuringARefresh_LeavesNoActiveToken()
    {
        await MigrateAsync();
        await AddUserAsync();

        for (var round = 0; round < 20; round++)
        {
            var token = await LoginAsync();

            await Task.WhenAll(
                Task.Run(() => RefreshAsync(token)),
                Task.Run(async () =>
                {
                    using var db = Db();
                    Assert.True(await RefreshTokenTests.Auth(db).RevokeRefreshTokenAsync(token));
                }));

            Assert.Equal(0, await ActiveAsync());
        }
    }

    [SqlFact]
    public async Task Cleanup_DeletesExpiredRowsInBatches_AndKeepsTheRest()
    {
        await MigrateAsync();
        await AddUserAsync();
        RefreshToken Row(int days, bool revoked) => new()
        {
            UserId = _user.Id,
            Token = RawToken(),
            ExpiresAt = DateTime.UtcNow.AddDays(days),
            IsRevoked = revoked
        };
        using var db = Db();
        db.RefreshTokens.AddRange(Enumerable.Range(0, RefreshTokenCleanupHostedService.BatchSize + 1).Select(i => Row(-1, i % 2 == 0)));
        db.RefreshTokens.AddRange(Row(1, revoked: false), Row(1, revoked: true));
        await db.SaveChangesAsync();

        Assert.Equal(RefreshTokenCleanupHostedService.BatchSize + 1,
            await RefreshTokenCleanupHostedService.DeleteExpiredAsync(db, CancellationToken.None));
        Assert.Equal(2, await db.RefreshTokens.CountAsync());
    }
}
