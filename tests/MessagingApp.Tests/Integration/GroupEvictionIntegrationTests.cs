using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MessagingApp.Api.Data;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Hubs;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using MessagingApp.Tests.Characterization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace MessagingApp.Tests.Integration;

// T3.3 (F-05): a user with two live hub connections loses access through the HTTP API and
// stops receiving the conversation's broadcasts on both, but is still told that they lost it.
[Collection(IntegrationCollection.Name)]
public class GroupEvictionIntegrationTests
{
    private readonly ApiWebApplicationFactory _factory;

    public GroupEvictionIntegrationTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData("remove", "GroupRemoved")]
    [InlineData("ban", "GroupRemoved")]
    [InlineData("leave", "GroupRemoved")]
    [InlineData("unsubscribe", "GroupRemoved")]
    [InlineData("delete", "GroupDeleted")]
    [InlineData("delete-channel", "GroupDeleted")]
    public async Task LosingAccess_StopsBroadcastsToEveryConnection(string action, string notice)
    {
        await using var node = Node(redis: "");
        await RunAsync(node, node, action, notice);
    }

    // The two connections are on different API nodes that share one Redis.
    [RedisTheory]
    [InlineData("remove", "GroupRemoved")]
    [InlineData("ban", "GroupRemoved")]
    [InlineData("leave", "GroupRemoved")]
    [InlineData("unsubscribe", "GroupRemoved")]
    [InlineData("delete", "GroupDeleted")]
    [InlineData("delete-channel", "GroupDeleted")]
    public async Task LosingAccess_StopsBroadcastsOnEveryNode(string action, string notice)
    {
        await using var nodeA = Node(RedisFactAttribute.ConnectionString!);
        await using var nodeB = Node(RedisFactAttribute.ConnectionString!);
        await RunAsync(nodeA, nodeB, action, notice);
    }

    private async Task RunAsync(
        WebApplicationFactory<Program> nodeA, WebApplicationFactory<Program> nodeB, string action, string notice)
    {
        using var ownerClient = nodeA.CreateClient();
        using var memberClient = nodeA.CreateClient();
        var owner = await RegisterAsync(ownerClient, "Owner");
        var member = await RegisterAsync(memberClient, "Member");
        var isChannel = action is "unsubscribe" or "delete-channel";
        var group = Seed(nodeA, owner.UserId, member.UserId, isChannel);
        var groupName = $"conversation:{group.ConversationId}";

        await using var ownerSocket = await HubSocket.ConnectAsync(nodeB, owner.AccessToken);
        await using var memberOnA = await HubSocket.ConnectAsync(nodeA, member.AccessToken);
        await using var memberOnB = await HubSocket.ConnectAsync(nodeB, member.AccessToken);
        HubSocket[] all = [ownerSocket, memberOnA, memberOnB];
        var hub = nodeA.Services.GetRequiredService<IHubContext<ChatHub>>();

        await hub.Clients.Group(groupName).SendAsync("Before");
        foreach (var socket in all)
        {
            await socket.ReadUntilAsync("Before");
        }

        var response = action switch
        {
            "remove" => await ownerClient.DeleteAsync($"/api/groups/{group.Id}/members/{member.UserId}"),
            "ban" => await ownerClient.PostAsJsonAsync($"/api/groups/{group.Id}/members/{member.UserId}/ban", new { }),
            "leave" => await memberClient.DeleteAsync($"/api/groups/{group.Id}/members/{member.UserId}"),
            "unsubscribe" => await memberClient.DeleteAsync($"/api/channels/{group.Id}/subscribe"),
            _ => await ownerClient.DeleteAsync($"/api/groups/{group.Id}"),
        };
        Assert.True(response.IsSuccessStatusCode, $"{action}: {response.StatusCode}");

        // "Fence" is addressed to the users, so it arrives whether or not they are in the
        // group. Group and user messages use separate backplane channels, so wait for the
        // owner to get "Secret" (nobody is left after a delete) and give a leak time to show.
        await hub.Clients.Group(groupName).SendAsync("Secret");
        if (!action.StartsWith("delete"))
        {
            await ownerSocket.ReadUntilAsync("Secret");
        }

        await Task.Delay(200);
        await hub.Clients.Users(owner.UserId.ToString(), member.UserId.ToString()).SendAsync("Fence");

        foreach (var socket in new[] { memberOnA, memberOnB })
        {
            var received = await socket.ReadUntilAsync("Fence");
            Assert.DoesNotContain("Secret", received);
            Assert.Single(received, notice);
        }

        var ownerReceived = await ownerSocket.ReadUntilAsync("Fence");
        Assert.DoesNotContain("Secret", ownerReceived);
    }

    // D-58: an approved member keeps the conversation, so the client must not be told to drop it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UnsubscribingAsAMember_KeepsBroadcastsAndSendsNoNotice(bool isSubscribed)
    {
        await using var node = Node(redis: "");
        using var ownerClient = node.CreateClient();
        using var memberClient = node.CreateClient();
        var owner = await RegisterAsync(ownerClient, "Owner");
        var member = await RegisterAsync(memberClient, "Member");
        Group group;
        using (var scope = node.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MessagingDbContext>();
            group = CharacterizationData.AddGroup(db, db.Users.Find(owner.UserId)!, type: "Channel");
            db.Channels.Add(new Channel { Id = group.Id });
            CharacterizationData.AddMember(db, group, db.Users.Find(member.UserId)!);
            if (isSubscribed)
            {
                db.UserChannels.Add(new UserChannel { ChannelId = group.Id, UserId = member.UserId });
            }

            db.SaveChanges();
        }

        await using var socket = await HubSocket.ConnectAsync(node, member.AccessToken);
        var hub = node.Services.GetRequiredService<IHubContext<ChatHub>>();

        var response = await memberClient.DeleteAsync($"/api/channels/{group.Id}/subscribe");
        Assert.True(response.IsSuccessStatusCode, response.StatusCode.ToString());

        await hub.Clients.Group($"conversation:{group.ConversationId}").SendAsync("Live");
        await hub.Clients.User(member.UserId.ToString()).SendAsync("Fence");
        var received = await socket.ReadUntilAsync("Fence");
        Assert.Contains("Live", received);
        Assert.DoesNotContain("GroupRemoved", received);
    }

    private WebApplicationFactory<Program> Node(string redis)
    {
        var messages = new Mock<IMessageService>();
        messages
            .Setup(m => m.GetPendingMessagesForUserAsync(It.IsAny<Guid>()))
            .ReturnsAsync(new List<MessageDto>());
        return _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:RedisConnection", redis);
            builder.ConfigureTestServices(services => services.AddSingleton(messages.Object));
        });
    }

    private static Group Seed(WebApplicationFactory<Program> node, Guid ownerId, Guid memberId, bool isChannel)
    {
        using var scope = node.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MessagingDbContext>();
        var group = CharacterizationData.AddGroup(db, db.Users.Find(ownerId)!, type: isChannel ? "Channel" : "Group");
        if (isChannel)
        {
            db.Channels.Add(new Channel { Id = group.Id });
            db.UserChannels.Add(new UserChannel { ChannelId = group.Id, UserId = memberId, NotificationSetting = "All" });
            db.UserConversations.Add(new UserConversation { ConversationId = group.ConversationId, UserId = memberId });
            db.SaveChanges();
        }
        else
        {
            CharacterizationData.AddMember(db, group, db.Users.Find(memberId)!);
        }

        return group;
    }

    private async Task<(string AccessToken, Guid UserId)> RegisterAsync(HttpClient client, string displayName)
    {
        var email = $"eviction-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/auth/send-otp", new { email })).EnsureSuccessStatusCode();
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new { email, otp = _factory.Email.LastOtpFor(email), displayName });
        register.EnsureSuccessStatusCode();
        var body = await register.Content.ReadFromJsonAsync<JsonElement>();
        var token = body.GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (token, body.GetProperty("user").GetProperty("id").GetGuid());
    }
}
