using System.Net.Http.Json;
using System.Text.Json;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace MessagingApp.Tests.Integration;

// T3.6 part (b), F-13: limits and validation of hub calls as a connected client sees them.
[Collection(IntegrationCollection.Name)]
public class HubGuardIntegrationTests
{
    private readonly ApiWebApplicationFactory _factory;
    private readonly Mock<IMessageService> _messages = new();

    public HubGuardIntegrationTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
        _messages.Setup(m => m.GetPendingMessagesForUserAsync(It.IsAny<Guid>())).ReturnsAsync([]);
    }

    [Fact]
    public async Task InvalidSends_AreRefusedWithTheClientMessageId()
    {
        await using var node = Node();
        await using var socket = await ConnectAsync(node);
        var conversationId = Guid.NewGuid();

        AssertAck(await socket.InvokeAsync("SendMessage",
            new { conversationId, content = new string('x', 5001), tempId = "long" }), "long", "invalid_request");
        AssertAck(await socket.InvokeAsync("SendMessage",
            new { conversationId, content = "hi", tempId = "many", mentions = Enumerable.Range(0, 101).Select(_ => Guid.NewGuid()) }),
            "many", "invalid_request");
        var longId = new string('i', 129);
        AssertAck(await socket.InvokeAsync("SendMessage",
            new { conversationId, content = "hi", tempId = longId }), longId, "invalid_request");
        AssertAck(await socket.InvokeAsync("SendMediaMessage",
            conversationId, "/x", "image", null, null, null, longId), longId, "invalid_request");

        // The longest allowed content passes the filter and reaches the hub method.
        AssertAck(await socket.InvokeAsync("SendMessage",
            new { conversationId, content = new string('x', 5000), tempId = "ok" }), "ok", "not_found");
    }

    [Fact]
    public async Task InvalidCommands_RaiseMessageError_AndDoNotReachTheService()
    {
        await using var node = Node();
        await using var socket = await ConnectAsync(node);
        _messages.Invocations.Clear();
        var target = Guid.NewGuid().ToString();
        (string Method, object?[] Arguments)[] calls =
        [
            ("EditMessage", ["m1", new string('x', 5001)]),
            ("EditMessage", ["m1", ""]),
            ("EditMessage", [null, "text"]),
            ("AddReaction", ["m1", new string('x', 33)]),
            ("AddReaction", ["m1", null]),
            ("ForwardMessages", ["m1", Enumerable.Repeat(target, 51), null]),
            ("ForwardMessages", ["m1", new[] { target }, new string('x', 5001)]),
        ];

        foreach (var (method, arguments) in calls)
        {
            var (result, events) = await socket.InvokeAsync(method, arguments);
            Assert.Equal(["MessageError"], events);
            // The result tells the web client which command was refused (HUB-ERRORS-IN-WEB).
            var error = method == "ForwardMessages" ? result!.Value.GetProperty("error") : result!.Value;
            Assert.Equal("Invalid request", error.GetString());
        }

        Assert.Empty(_messages.Invocations);
    }

    [Fact]
    public async Task TooManySends_AreRefusedOnEveryConnectionOfTheUser_AndNobodyElse()
    {
        await using var node = Node();
        var token = await RegisterAsync(node);
        await using var phone = await HubSocket.ConnectAsync(node, token);
        await using var laptop = await HubSocket.ConnectAsync(node, token);
        await using var other = await ConnectAsync(node);

        for (var i = 0; i < 20; i++)
        {
            AssertAck(await SendAsync(i % 2 == 0 ? phone : laptop, "a"), "a", "not_found");
        }

        // server_error is the code that makes the web client's queue retry.
        AssertAck(await SendAsync(phone, "b"), "b", "server_error");
        AssertAck(await SendAsync(laptop, "c"), "c", "server_error");
        AssertAck(await SendAsync(other, "d"), "d", "not_found");

        // Other commands of the limited user still work.
        var (_, events) = await phone.InvokeAsync("TypingIndicator", Guid.NewGuid(), true);
        Assert.Empty(events);
        (_, events) = await phone.InvokeAsync("AddReaction", "m1", "+1");
        Assert.Equal(["MessageError"], events);
        _messages.Verify(m => m.AddReactionAsync("m1", It.IsAny<Guid>(), "+1"), Times.Once);
    }

    // The web client joins every group again on each reload of its conversation list.
    [Fact]
    public async Task ManyJoins_DoNotUseUpTheLimitOfOtherCommands()
    {
        await using var node = Node();
        await using var socket = await ConnectAsync(node);
        for (var i = 0; i < 250; i++)
        {
            await socket.InvokeAsync("JoinGroup", Guid.NewGuid());
        }

        await socket.InvokeAsync("EditMessage", "m1", "text");

        _messages.Verify(m => m.EditMessageAsync("m1", It.IsAny<Guid>(), "text"), Times.Once);
    }

    private static Task<(JsonElement? Result, List<string> Events)> SendAsync(HubSocket socket, string tempId)
        => socket.InvokeAsync("SendMessage", new { conversationId = Guid.NewGuid(), content = "hi", tempId });

    private static void AssertAck((JsonElement? Result, List<string> Events) call, string tempId, string error)
    {
        Assert.Equal(["MessageError"], call.Events);
        var ack = call.Result!.Value;
        Assert.Equal(
            (tempId, "failed", error),
            (ack.GetProperty("clientMessageId").GetString(), ack.GetProperty("status").GetString(), ack.GetProperty("error").GetString()));
    }

    private WebApplicationFactory<Program> Node() => _factory.WithWebHostBuilder(builder =>
    {
        builder.UseSetting("ConnectionStrings:RedisConnection", "");
        builder.ConfigureTestServices(services => services.AddSingleton(_messages.Object));
    });

    private async Task<HubSocket> ConnectAsync(WebApplicationFactory<Program> node)
        => await HubSocket.ConnectAsync(node, await RegisterAsync(node));

    private async Task<string> RegisterAsync(WebApplicationFactory<Program> node)
    {
        using var client = node.CreateClient();
        var email = $"hub-guard-{Guid.NewGuid():N}@example.com";
        (await client.PostAsJsonAsync("/api/auth/send-otp", new { email })).EnsureSuccessStatusCode();
        var register = await client.PostAsJsonAsync(
            "/api/auth/register", new { email, otp = _factory.Email.LastOtpFor(email), displayName = "Hub Guard" });
        register.EnsureSuccessStatusCode();
        return (await register.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
    }
}
