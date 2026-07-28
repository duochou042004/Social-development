using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MessagingApp.Tests.Integration;

[Collection(IntegrationCollection.Name)]
public class StickerFlowIntegrationTests
{
    private readonly ApiWebApplicationFactory _factory;

    public StickerFlowIntegrationTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task CatalogPack_CanBeAddedListedAndRemoved()
    {
        using var client = _factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                HandleCookies = true,
            });
        var accessToken = await RegisterAsync(client);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

        var optionalPack = NewPack("Optional Integration Pack", false);
        var defaultPack = NewPack("Default Integration Pack", true);
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<MessagingDbContext>();
            context.StickerPacks.AddRange(optionalPack, defaultPack);
            context.Stickers.Add(new Sticker
            {
                Id = Guid.NewGuid(),
                StickerPackId = optionalPack.Id,
                ImageUrl = "https://example.com/sticker.png",
                Name = "Integration Sticker",
                Order = 0,
            });
            await context.SaveChangesAsync();
        }

        Assert.True(
            await ListContainsAsync(
                client,
                "/api/stickers/packs",
                optionalPack.Id));
        Assert.False(
            await ListContainsAsync(
                client,
                "/api/stickers/my-packs",
                optionalPack.Id));

        var add = await client.PostAsJsonAsync(
            "/api/stickers/my-packs/add",
            new { stickerPackId = optionalPack.Id });
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);
        Assert.True(
            await ListContainsAsync(
                client,
                "/api/stickers/my-packs",
                optionalPack.Id));

        var duplicate = await client.PostAsJsonAsync(
            "/api/stickers/my-packs/add",
            new { stickerPackId = optionalPack.Id });
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);

        var addDefault = await client.PostAsJsonAsync(
            "/api/stickers/my-packs/add",
            new { stickerPackId = defaultPack.Id });
        Assert.Equal(HttpStatusCode.BadRequest, addDefault.StatusCode);

        var remove = await client.DeleteAsync(
            $"/api/stickers/my-packs/{optionalPack.Id}");
        Assert.Equal(HttpStatusCode.OK, remove.StatusCode);
        Assert.False(
            await ListContainsAsync(
                client,
                "/api/stickers/my-packs",
                optionalPack.Id));

        var removeAgain = await client.DeleteAsync(
            $"/api/stickers/my-packs/{optionalPack.Id}");
        Assert.Equal(HttpStatusCode.NotFound, removeAgain.StatusCode);
    }

    private async Task<string> RegisterAsync(HttpClient client)
    {
        var email = $"sticker-flow-{Guid.NewGuid():N}@example.com";
        var send = await client.PostAsJsonAsync(
            "/api/auth/send-otp",
            new { email });
        Assert.Equal(HttpStatusCode.OK, send.StatusCode);
        var otp = _factory.Email.LastOtpFor(email);
        Assert.NotNull(otp);

        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                otp,
                displayName = "Sticker Flow User",
            });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        using var document = JsonDocument.Parse(
            await register.Content.ReadAsStringAsync());
        return document.RootElement
            .GetProperty("accessToken")
            .GetString()!;
    }

    private static async Task<bool> ListContainsAsync(
        HttpClient client,
        string path,
        Guid packId)
    {
        var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());
        return document.RootElement
            .EnumerateArray()
            .Any(pack => pack.GetProperty("id").GetGuid() == packId);
    }

    private static StickerPack NewPack(string name, bool isDefault)
        => new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            IconUrl = "https://example.com/icon.png",
            IsDefault = isDefault,
            CreatedAt = DateTime.UtcNow,
        };
}
