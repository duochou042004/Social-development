using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MessagingApp.Tests;

public class StickerServiceTests
{
    [Fact]
    public async Task GetUserStickerPacks_ReturnsDefaultsThenInstalledOptionalPacks()
    {
        await using var context = CreateContext();
        var user = NewUser();
        var firstDefault = NewPack("First Default", isDefault: true, offset: 0);
        var secondDefault = NewPack("Second Default", isDefault: true, offset: 1);
        var optional = NewPack("Optional", isDefault: false, offset: 2);
        context.AddRange(user, firstDefault, secondDefault, optional);
        context.UserStickerPacks.AddRange(
            new UserStickerPack
            {
                UserId = user.Id,
                StickerPackId = firstDefault.Id,
                Order = 0,
            },
            new UserStickerPack
            {
                UserId = user.Id,
                StickerPackId = optional.Id,
                Order = 1,
            });
        await context.SaveChangesAsync();
        var service = CreateService(context);

        var packs = await service.GetUserStickerPacksAsync(user.Id);

        Assert.Equal(
            new[] { firstDefault.Id, secondDefault.Id, optional.Id },
            packs.Select(pack => pack.Id));
    }

    [Fact]
    public async Task AddStickerPack_AcceptsOnlyExistingOptionalPacksOnce()
    {
        await using var context = CreateContext();
        var user = NewUser();
        var defaultPack = NewPack("Default", isDefault: true);
        var optional = NewPack("Optional", isDefault: false);
        context.AddRange(user, defaultPack, optional);
        await context.SaveChangesAsync();
        var service = CreateService(context);

        Assert.False(
            await service.AddStickerPackToUserAsync(
                user.Id,
                defaultPack.Id));
        Assert.False(
            await service.AddStickerPackToUserAsync(
                user.Id,
                Guid.NewGuid()));
        Assert.True(
            await service.AddStickerPackToUserAsync(
                user.Id,
                optional.Id));
        Assert.False(
            await service.AddStickerPackToUserAsync(
                user.Id,
                optional.Id));

        var membership = Assert.Single(context.UserStickerPacks);
        Assert.Equal(optional.Id, membership.StickerPackId);
        Assert.Equal(0, membership.Order);
    }

    [Fact]
    public async Task RemoveStickerPack_RejectsDefaultsAndIsIdempotentForMissingPack()
    {
        await using var context = CreateContext();
        var user = NewUser();
        var defaultPack = NewPack("Default", isDefault: true);
        var optional = NewPack("Optional", isDefault: false);
        context.AddRange(user, defaultPack, optional);
        context.UserStickerPacks.Add(new UserStickerPack
        {
            UserId = user.Id,
            StickerPackId = optional.Id,
        });
        await context.SaveChangesAsync();
        var service = CreateService(context);

        Assert.False(
            await service.RemoveStickerPackFromUserAsync(
                user.Id,
                defaultPack.Id));
        Assert.True(
            await service.RemoveStickerPackFromUserAsync(
                user.Id,
                optional.Id));
        Assert.False(
            await service.RemoveStickerPackFromUserAsync(
                user.Id,
                optional.Id));
        Assert.Empty(context.UserStickerPacks);
    }

    private static MessagingDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<MessagingDbContext>()
            .UseInMemoryDatabase($"sticker-tests-{Guid.NewGuid():N}")
            .Options;
        return new MessagingDbContext(options);
    }

    private static StickerService CreateService(MessagingDbContext context)
        => new(context, NullLogger<StickerService>.Instance);

    private static User NewUser()
        => new()
        {
            Id = Guid.NewGuid(),
            Email = $"sticker-{Guid.NewGuid():N}@example.com",
            DisplayName = "Sticker User",
        };

    private static StickerPack NewPack(
        string name,
        bool isDefault,
        int offset = 0)
        => new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            IconUrl = "https://example.com/icon.png",
            IsDefault = isDefault,
            CreatedAt = DateTime.UtcNow.AddMinutes(offset),
        };
}
