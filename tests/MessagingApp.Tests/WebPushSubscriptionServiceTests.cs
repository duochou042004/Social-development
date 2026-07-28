using MessagingApp.Api.Configuration;
using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace MessagingApp.Tests;

public class WebPushSubscriptionServiceTests
{
    [Fact]
    public void Validate_RequiresAllowedEndpointAndBrowserKeys()
    {
        using var context = CreateContext();
        var service = CreateService(context);
        var valid = NewInput();

        Assert.Null(service.Validate(valid));
        Assert.NotNull(service.Validate(
            valid with { Endpoint = "https://example.com/push/one" }));
        Assert.NotNull(service.Validate(
            valid with { Endpoint = "http://fcm.googleapis.com/push/one" }));
        Assert.NotNull(service.Validate(valid with { P256dh = "invalid" }));
        Assert.NotNull(service.Validate(valid with { Auth = "invalid" }));
    }

    [Fact]
    public async Task Register_UpdatesAndTransfersExistingBrowserSubscription()
    {
        await using var context = CreateContext();
        var firstUser = NewUser("first");
        var secondUser = NewUser("second");
        context.Users.AddRange(firstUser, secondUser);
        await context.SaveChangesAsync();
        var service = CreateService(context);
        var input = NewInput();

        var created = await service.RegisterAsync(firstUser.Id, input);
        var transferred = await service.RegisterAsync(
            secondUser.Id,
            input with { DeviceName = "Updated browser" });

        Assert.Equal(created.Id, transferred.Id);
        var stored = Assert.Single(context.WebPushSubscriptions);
        Assert.Equal(secondUser.Id, stored.UserId);
        Assert.Equal("Updated browser", stored.DeviceName);
    }

    [Fact]
    public async Task Unregister_IsIdempotentAndScopedToCurrentUser()
    {
        await using var context = CreateContext();
        var owner = NewUser("owner");
        var other = NewUser("other");
        context.Users.AddRange(owner, other);
        await context.SaveChangesAsync();
        var service = CreateService(context);
        var input = NewInput();
        await service.RegisterAsync(owner.Id, input);

        Assert.False(await service.UnregisterAsync(other.Id, input.Endpoint));
        Assert.True(await service.UnregisterAsync(owner.Id, input.Endpoint));
        Assert.False(await service.UnregisterAsync(owner.Id, input.Endpoint));
        Assert.Empty(context.WebPushSubscriptions);
    }

    private static MessagingDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<MessagingDbContext>()
            .UseInMemoryDatabase($"web-push-subscriptions-{Guid.NewGuid():N}")
            .Options;
        return new MessagingDbContext(options);
    }

    private static WebPushSubscriptionService CreateService(
        MessagingDbContext context)
        => new(
            context,
            Options.Create(new WebPushSettings
            {
                AllowedEndpointHosts =
                    "fcm.googleapis.com;*.push.example.test",
            }));

    internal static WebPushSubscriptionInput NewInput()
    {
        var publicKey = new byte[65];
        publicKey[0] = 4;
        return new WebPushSubscriptionInput(
            $"https://fcm.googleapis.com/fcm/send/{Guid.NewGuid():N}",
            ToBase64Url(publicKey),
            ToBase64Url(new byte[16]),
            "Test browser");
    }

    internal static User NewUser(string name)
        => new()
        {
            Id = Guid.NewGuid(),
            Email = $"{name}-{Guid.NewGuid():N}@example.test",
            DisplayName = name,
        };

    internal static string ToBase64Url(byte[] bytes)
        => Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
