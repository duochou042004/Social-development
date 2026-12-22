using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace MessagingApp.Tests.Integration;

// Minimal SignalR JSON client over the test server's WebSocket, so the tests need no
// extra client package.
internal sealed class HubSocket : IAsyncDisposable
{
    private const char RecordSeparator = '\u001e';
    private readonly WebSocket _socket;
    private readonly Queue<string> _records = new();
    private string _partial = "";
    private int _calls;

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

    // Calls a hub method; returns its result and the events received before the completion.
    public async Task<(JsonElement? Result, List<string> Events)> InvokeAsync(string method, params object?[] arguments)
    {
        var id = $"call-{++_calls}";
        await SendAsync(JsonSerializer.Serialize(new { type = 1, invocationId = id, target = method, arguments }));
        var events = new List<string>();
        while (true)
        {
            using var record = JsonDocument.Parse(await ReadRecordAsync());
            var root = record.RootElement;
            if (root.TryGetProperty("target", out var target))
            {
                events.Add(target.GetString()!);
            }
            else if (root.GetProperty("type").GetInt32() == 3 && root.GetProperty("invocationId").GetString() == id)
            {
                Assert.False(root.TryGetProperty("error", out var error), error.ToString());
                return (root.TryGetProperty("result", out var result) ? result.Clone() : null, events);
            }
        }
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
