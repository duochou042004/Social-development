using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using MessagingApp.Tests.Characterization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MessagingApp.Tests.Integration;

// F-34 over HTTP: asking to join a group that requires approval answers 200, but the group
// and its messages stay closed until an administrator approves.
[Collection(IntegrationCollection.Name)]
public class PendingMemberJoinIntegrationTests
{
    private readonly ApiWebApplicationFactory _factory;

    public PendingMemberJoinIntegrationTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task JoinWithApproval_AnswersOk_AndOpensTheGroupOnlyAfterApproval()
    {
        // One node without Redis, and messages in memory instead of MongoDB.
        var store = new InMemoryMessageStore();
        await using var node = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:RedisConnection", "");
            builder.ConfigureTestServices(services => services.AddSingleton(store.Context));
        });
        using var ownerClient = node.CreateClient();
        using var joinerClient = node.CreateClient();
        var ownerId = await RegisterAsync(ownerClient, "Owner");
        var joinerId = await RegisterAsync(joinerClient, "Joiner");
        var (group, token) = Seed(node, ownerId);

        var join = await joinerClient.PostAsJsonAsync($"/api/invite/{token}/join", new { });

        Assert.Equal(HttpStatusCode.OK, join.StatusCode);
        var body = await join.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(group.ConversationId, body.GetProperty("conversationId").GetGuid());
        Assert.True(body.GetProperty("isPendingApproval").GetBoolean());
        Assert.Equal(0, body.GetProperty("members").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await joinerClient.GetAsync($"/api/groups/{group.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await joinerClient.GetAsync($"/api/messages/{group.ConversationId}")).StatusCode);

        var approve = await ownerClient.PostAsync($"/api/groups/{group.Id}/pending-members/{joinerId}/approve", null);

        Assert.Equal(HttpStatusCode.OK, approve.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await joinerClient.GetAsync($"/api/groups/{group.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await joinerClient.GetAsync($"/api/messages/{group.ConversationId}")).StatusCode);
    }

    private static (Group Group, string Token) Seed(WebApplicationFactory<Program> node, Guid ownerId)
    {
        using var scope = node.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MessagingDbContext>();
        var group = CharacterizationData.AddGroup(db, db.Users.Find(ownerId)!);
        group.Settings!.RequireApprovalToJoin = true;
        var link = new GroupInviteLink { GroupId = group.Id, CreatedById = ownerId, Token = Guid.NewGuid().ToString("N") };
        db.GroupInviteLinks.Add(link);
        db.SaveChanges();
        return (group, link.Token);
    }

    private async Task<Guid> RegisterAsync(HttpClient client, string displayName)
    {
        var email = $"pending-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/auth/send-otp", new { email })).EnsureSuccessStatusCode();
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new { email, otp = _factory.Email.LastOtpFor(email), displayName });
        register.EnsureSuccessStatusCode();
        var body = await register.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString()!);
        return body.GetProperty("user").GetProperty("id").GetGuid();
    }
}
