using MessagingApp.Api.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MessagingApp.Tests;

public class OtpServiceTests
{
    private static OtpService CreateService() => new(new FakeDistributedCache(), NewCounter(), NullLogger<OtpService>.Instance);

    internal static IAttemptCounter NewCounter() => new InMemoryAttemptCounter(new MemoryCache(new MemoryCacheOptions()));

    internal static string WrongCode(string code) => code == "000000" ? "111111" : "000000";

    [Fact]
    public async Task Generate_Then_Validate_Succeeds()
    {
        var service = CreateService();
        const string email = "user@example.com";

        var otp = await service.GenerateOtpAsync(email);

        Assert.Matches("^[0-9]{6}$", otp);
        Assert.True(await service.ValidateOtpAsync(email, otp));
    }

    [Fact]
    public async Task Validate_WrongCode_Fails()
    {
        var service = CreateService();
        const string email = "user@example.com";
        await service.GenerateOtpAsync(email);

        Assert.False(await service.ValidateOtpAsync(email, "000000"));
    }

    [Fact]
    public async Task Otp_IsSingleUse()
    {
        var service = CreateService();
        const string email = "user@example.com";
        var otp = await service.GenerateOtpAsync(email);

        Assert.True(await service.ValidateOtpAsync(email, otp));
        // A replay of the same code must fail.
        Assert.False(await service.ValidateOtpAsync(email, otp));
    }

    [Fact]
    public async Task Validate_UnknownIdentifier_Fails()
    {
        var service = CreateService();
        Assert.False(await service.ValidateOtpAsync("nobody@example.com", "123456"));
    }

    [Fact]
    public async Task Identifier_IsCaseInsensitive()
    {
        var service = CreateService();
        var otp = await service.GenerateOtpAsync("User@Example.com");

        Assert.True(await service.ValidateOtpAsync("user@example.com", otp));
    }

    [Fact]
    public async Task LastAttemptOfTheBudget_StillAcceptsTheCode()
    {
        var service = CreateService();
        var otp = await service.GenerateOtpAsync("user@example.com");
        await GuessWrongAsync(service, otp, OtpService.MaxAttempts - 1);

        Assert.True(await service.ValidateOtpAsync("user@example.com", otp));
    }

    [Fact]
    public async Task ExhaustedBudget_InvalidatesTheCode_AndANewCodeStartsANewBudget()
    {
        var service = CreateService();
        var otp = await service.GenerateOtpAsync("user@example.com");
        await GuessWrongAsync(service, otp, OtpService.MaxAttempts);

        Assert.False(await service.ValidateOtpAsync("user@example.com", otp));
        Assert.False(await service.HasActiveOtpAsync("user@example.com"));

        var next = await service.GenerateOtpAsync("user@example.com");
        await GuessWrongAsync(service, next, OtpService.MaxAttempts - 1);
        Assert.True(await service.ValidateOtpAsync("user@example.com", next));
    }

    // The cache read finishes for every guess before the first one is counted.
    [Fact]
    public async Task ParallelGuesses_CannotExceedTheBudget()
    {
        var cache = new FakeDistributedCache();
        var counter = new GatedCounter();
        var service = new OtpService(cache, counter, NullLogger<OtpService>.Instance);
        var otp = await service.GenerateOtpAsync("user@example.com");

        var wrong = Enumerable.Range(0, OtpService.MaxAttempts)
            .Select(_ => service.ValidateOtpAsync("user@example.com", WrongCode(otp))).ToList();
        var right = service.ValidateOtpAsync("user@example.com", otp);
        counter.Open();

        Assert.All(await Task.WhenAll(wrong), Assert.False);
        Assert.False(await right);
    }

    [Fact]
    public async Task Budget_IsPerIdentifier()
    {
        var service = CreateService();
        var otp = await service.GenerateOtpAsync("user@example.com");
        var other = await service.GenerateOtpAsync("other@example.com");
        await GuessWrongAsync(service, otp, OtpService.MaxAttempts);

        Assert.True(await service.ValidateOtpAsync("other@example.com", other));
    }

    [Fact]
    public async Task ResendCooldown_EndsWithASuccessfulCode_NotWithInvalidation()
    {
        var service = CreateService();
        Assert.True(await service.TryStartSendAsync("user@example.com"));
        Assert.False(await service.TryStartSendAsync(" User@Example.com "));

        var undelivered = await service.GenerateOtpAsync("user@example.com");
        await service.InvalidateOtpAsync("user@example.com");
        Assert.False(await service.ValidateOtpAsync("user@example.com", undelivered));
        Assert.False(await service.TryStartSendAsync("user@example.com"));

        var otp = await service.GenerateOtpAsync("user@example.com");
        Assert.True(await service.ValidateOtpAsync("user@example.com", otp));
        Assert.True(await service.TryStartSendAsync("user@example.com"));
    }

    private static async Task GuessWrongAsync(OtpService service, string otp, int times)
    {
        for (var i = 0; i < times; i++)
        {
            Assert.False(await service.ValidateOtpAsync("User@Example.com", WrongCode(otp)));
        }
    }

    // Numbers each increment at once but answers only after Open.
    private sealed class GatedCounter : IAttemptCounter
    {
        private readonly IAttemptCounter _inner = NewCounter();
        private readonly TaskCompletionSource _gate = new();

        public void Open() => _gate.SetResult();

        public async Task<long> IncrementAsync(string key, TimeSpan window)
        {
            var count = await _inner.IncrementAsync(key, window);
            await _gate.Task;
            return count;
        }

        public Task ResetAsync(string key) => _inner.ResetAsync(key);
        public Task<TimeSpan> RemainingAsync(string key) => _inner.RemainingAsync(key);
    }
}
