using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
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

    // Minimal SignalR JSON client over the test server's WebSocket, so the tests need no
    // extra client package.
    private sealed class HubSocket : IAsyncDisposable
    {
        private const char RecordSeparator = '\u001e';
        private readonly WebSocket _socket;
        private readonly Queue<string> _records = new();
        private string _partial = "";

        private HubSocket(WebSocket socket)
        {
            _socket = socket;
        }

        public static async Task<HubSocket> ConnectAsync(WebApplicationFactory<Program> node, string accessToken)
        {
            var url = new Uri(node.Server.BaseAddress, $"hubs/chat?access_token={accessToken}");
            var socket = new HubSocket(await node.Server.CreateWebSocketClient().ConnectAsync(url, CancellationToken.None));
            await socket.SendAsync("""{"protocol":"json","version":1}""");
            Assert.Equal("{}", await socket.ReadRecordAsync());

            // The hub handles invocations only after OnConnectedAsync, so the reply to this
            // no-op call means the connection has joined its groups.
            await socket.SendAsync($$"""{"type":1,"invocationId":"1","target":"LeaveGroup","arguments":["{{Guid.NewGuid()}}"]}""");
            while (JsonDocument.Parse(await socket.ReadRecordAsync()).RootElement.GetProperty("type").GetInt32() != 3)
            {
            }

            return socket;
        }

        // Names of the events received up to and including the named one.
        public async Task<List<string>> ReadUntilAsync(string eventName)
        {
            var received = new List<string>();
            while (!received.Contains(eventName))
            {
                using var record = JsonDocument.Parse(await ReadRecordAsync());
                if (record.RootElement.TryGetProperty("target", out var target))
                {
                    received.Add(target.GetString()!);
                }
            }

            return received;
        }

        public ValueTask DisposeAsync()
        {
            _socket.Abort();
            _socket.Dispose();
            return ValueTask.CompletedTask;
        }

        private Task SendAsync(string json)
            => _socket.SendAsync(Encoding.UTF8.GetBytes(json + RecordSeparator), WebSocketMessageType.Text, true, CancellationToken.None);

        private async Task<string> ReadRecordAsync()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var buffer = new byte[8192];
            while (_records.Count == 0)
            {
                var result = await _socket.ReceiveAsync(buffer, timeout.Token);
                Assert.NotEqual(WebSocketMessageType.Close, result.MessageType);
                var parts = (_partial + Encoding.UTF8.GetString(buffer, 0, result.Count)).Split(RecordSeparator);
                _partial = parts[^1];
                foreach (var record in parts[..^1])
                {
                    _records.Enqueue(record);
                }
            }

            return _records.Dequeue();
        }
    }
}
