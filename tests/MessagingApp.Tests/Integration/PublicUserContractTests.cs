using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MessagingApp.Api.Data;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Xunit;

namespace MessagingApp.Tests.Integration;

/// <summary>
/// F-09: email and phone reach only the account owner, and search does not match a part of them.
/// </summary>
[Collection(IntegrationCollection.Name)]
public class PublicUserContractTests : IDisposable
{
    private readonly ApiWebApplicationFactory _factory;
    private readonly WebApplicationFactory<Program> _app;

    public PublicUserContractTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
        var messages = new Mock<IMessageService>();
        messages.Setup(service => service.GetLastMessageAsync(It.IsAny<Guid>())).ReturnsAsync((MessageDto?)null);
        _app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Replace(ServiceDescriptor.Singleton(messages.Object))));
    }

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task ResponsesAboutAnotherUser_HaveNoEmailOrPhone()
    {
        var caller = await RegisterAsync();
        var other = await RegisterAsync();

        AssertPublic(Assert.Single((await GetAsync(caller, $"/api/users/search?q={other.DisplayName}")).EnumerateArray()), other);
        AssertPublic(await GetAsync(caller, $"/api/users/{other.Id}"), other);

        // The first POST creates the conversation, the second returns the existing one.
        var conversationId = Guid.Empty;
        for (var i = 0; i < 2; i++)
        {
            var response = await caller.Client.PostAsJsonAsync("/api/conversations", new { participantUserId = other.Id });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var conversation = await response.Content.ReadFromJsonAsync<JsonElement>();
            conversationId = conversation.GetProperty("id").GetGuid();
            AssertPublicParticipants(conversation, other);
        }

        AssertPublicParticipants(await GetAsync(caller, $"/api/conversations/{conversationId}"), other);
        var listed = Assert.Single((await GetAsync(caller, "/api/conversations")).EnumerateArray());
        AssertPublic(listed.GetProperty("otherUser"), other);
    }

    [Fact]
    public async Task OwnProfile_KeepsEmailAndPhone()
    {
        var caller = await RegisterAsync();

        var privacy = await caller.Client.PutAsJsonAsync("/api/users/me/privacy", new { showLastSeen = false });
        var profile = await caller.Client.PutAsJsonAsync("/api/users/me", new { displayName = caller.DisplayName });

        foreach (var own in new[]
                 {
                     await GetAsync(caller, "/api/users/me"),
                     await GetAsync(caller, $"/api/users/{caller.Id}"),
                     await privacy.Content.ReadFromJsonAsync<JsonElement>(),
                     await profile.Content.ReadFromJsonAsync<JsonElement>(),
                 })
        {
            Assert.Equal(caller.Email, own.GetProperty("email").GetString());
            Assert.Equal(caller.Phone, own.GetProperty("phoneNumber").GetString());
        }
    }

    [Fact]
    public async Task Search_MatchesTheWholeEmailOrTheDisplayName_NotAPartOfEmailOrPhone()
    {
        var caller = await RegisterAsync();
        var other = await RegisterAsync();

        Assert.Equal([other.Id], await SearchAsync(caller, other.Email));
        Assert.Equal([other.Id], await SearchAsync(caller, $" {other.Email.ToUpperInvariant()} "));
        Assert.Equal([other.Id], await SearchAsync(caller, other.DisplayName[3..^3]));
        Assert.Equal([other.Id], await SearchAsync(caller, $" {other.DisplayName}  "));

        Assert.Empty(await SearchAsync(caller, other.Email[..^1]));
        Assert.Empty(await SearchAsync(caller, other.Email[1..]));
        Assert.Empty(await SearchAsync(caller, "@example"));
        Assert.Empty(await SearchAsync(caller, other.Phone));
        Assert.Empty(await SearchAsync(caller, other.Phone[..8]));
    }

    [Theory]
    [InlineData("N ")]
    [InlineData(" N ")]
    public async Task Search_NeedsTwoCharactersWithoutTheSpacesAround(string query)
    {
        var caller = await RegisterAsync();

        var response = await caller.Client.GetAsync($"/api/users/search?q={Uri.EscapeDataString(query)}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "Query must be at least 2 characters",
            (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString());
    }

    [Fact]
    public async Task Profile_HidesLastSeen_WhenItsOwnerTurnedItOff()
    {
        var caller = await RegisterAsync();
        var other = await RegisterAsync();
        Assert.Equal(JsonValueKind.String, (await GetAsync(caller, $"/api/users/{other.Id}")).GetProperty("lastSeenAt").ValueKind);

        await other.Client.PutAsJsonAsync("/api/users/me/privacy", new { showLastSeen = false });

        var profile = await GetAsync(caller, $"/api/users/{other.Id}");
        Assert.Equal(JsonValueKind.Null, profile.GetProperty("lastSeenAt").ValueKind);
        Assert.False(profile.GetProperty("showLastSeen").GetBoolean());
    }

    private static void AssertPublicParticipants(JsonElement conversation, TestUser other)
    {
        var participants = conversation.GetProperty("participants").EnumerateArray().ToList();
        Assert.Equal(2, participants.Count);
        Assert.All(participants, AssertNoIdentifiers);
        AssertPublic(participants.Single(p => p.GetProperty("id").GetGuid() == other.Id), other);
    }

    private static void AssertPublic(JsonElement user, TestUser expected)
    {
        Assert.Equal(expected.Id, user.GetProperty("id").GetGuid());
        Assert.Equal(expected.DisplayName, user.GetProperty("displayName").GetString());
        AssertNoIdentifiers(user);
    }

    private static void AssertNoIdentifiers(JsonElement user)
    {
        Assert.False(user.TryGetProperty("email", out _));
        Assert.False(user.TryGetProperty("phoneNumber", out _));
    }

    private static async Task<JsonElement> GetAsync(TestUser caller, string url)
    {
        var response = await caller.Client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<Guid[]> SearchAsync(TestUser caller, string query)
        => (await GetAsync(caller, $"/api/users/search?q={Uri.EscapeDataString(query)}"))
            .EnumerateArray().Select(user => user.GetProperty("id").GetGuid()).ToArray();

    private async Task<TestUser> RegisterAsync()
    {
        var client = _app.CreateClient();
        var email = $"mail-{Guid.NewGuid():N}@example.com";
        var displayName = $"Name {Guid.NewGuid():N}";
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/send-otp", new { email })).StatusCode);
        var register = await client.PostAsJsonAsync(
            "/api/auth/register", new { email, otp = _factory.Email.LastOtpFor(email), displayName });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        var body = await register.Content.ReadFromJsonAsync<JsonElement>();
        var id = body.GetProperty("user").GetProperty("id").GetGuid();
        Assert.Equal(email, body.GetProperty("user").GetProperty("email").GetString());
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString());

        // Registration sets no phone; older accounts have one.
        var phone = $"+84{Random.Shared.NextInt64(1_000_000_000, 9_999_999_999)}";
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MessagingDbContext>();
        var user = (await db.Users.FindAsync(id))!;
        user.PhoneNumber = phone;
        user.LastSeenAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return new TestUser(client, id, email, phone, displayName);
    }

    private sealed record TestUser(HttpClient Client, Guid Id, string Email, string Phone, string DisplayName);
}
