using System.Reflection;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Hubs;
using MessagingApp.Api.Services;
using MessagingApp.Tests.Characterization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace MessagingApp.Tests;

// T3.6 part (b), F-13: the filter in front of every ChatHub call.
public class HubGuardFilterTests
{
    private readonly RecordingHubClients _clients = new("caller");
    private readonly Mock<IAttemptCounter> _counter = new();
    private readonly Guid _user = Guid.NewGuid();
    private bool _reachedTheHub;

    // Everything a client can call; a new method is covered without a change here.
    public static TheoryData<string> Methods => new(typeof(ChatHub)
        .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
        .Where(m => m.GetBaseDefinition() == m)
        .Select(m => m.Name));

    [Theory]
    [MemberData(nameof(Methods))]
    public async Task ACallOverTheLimit_DoesNotReachTheHub(string method)
    {
        var limit = HubGuardFilter.LimitFor(method);
        GivenCount(limit.Max + 1);

        var result = await InvokeAsync(method, ValidArguments(method));

        Assert.False(_reachedTheHub);
        _counter.Verify(c => c.IncrementAsync($"hub:{limit.Name}:{_user}", limit.Window), Times.Once);
        var silent = method is "TypingIndicator" or "MessageRead" or "MarkConversationAsRead";
        Assert.Equal(silent ? 0 : 1, _clients.Method("MessageError").Count());
        const string refusal = "Too many requests. Please slow down.";
        switch (method)
        {
            case "SendMessage" or "SendMediaMessage":
                Assert.Equal(new SendAck("client-1", null, SendAck.Failed, null, SendAckErrors.ServerError), result);
                break;
            case "ForwardMessages":
                var forward = Assert.IsType<ForwardResult>(result);
                Assert.Equal(refusal, forward.Error);
                Assert.Equal(["c1"], forward.Refused);
                break;
            case "EditMessage" or "DeleteMessage" or "AddReaction" or "RemoveReaction" or "ForwardMessage":
                Assert.Equal(refusal, result);
                break;
            default:
                Assert.Null(result);
                break;
        }
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public async Task ACallAtTheLimit_ReachesTheHub(string method)
    {
        GivenCount(HubGuardFilter.LimitFor(method).Max);

        await InvokeAsync(method, ValidArguments(method));

        Assert.True(_reachedTheHub);
        Assert.Empty(_clients.Sends);
    }

    // Every reference argument a method cannot do without.
    [Theory]
    [InlineData("SendMessage", 0)]
    [InlineData("SendMediaMessage", 1)]
    [InlineData("SendMediaMessage", 2)]
    [InlineData("EditMessage", 0)]
    [InlineData("EditMessage", 1)]
    [InlineData("DeleteMessage", 0)]
    [InlineData("AddReaction", 0)]
    [InlineData("AddReaction", 1)]
    [InlineData("RemoveReaction", 0)]
    [InlineData("RemoveReaction", 1)]
    [InlineData("ForwardMessage", 0)]
    [InlineData("ForwardMessage", 1)]
    [InlineData("ForwardMessages", 0)]
    [InlineData("ForwardMessages", 1)]
    [InlineData("MessageRead", 0)]
    public async Task AMissingArgument_DoesNotReachTheHub(string method, int index)
    {
        GivenCount(1);
        var arguments = ValidArguments(method);
        arguments[index] = null;

        var result = await InvokeAsync(method, arguments);

        Assert.False(_reachedTheHub);
        if (method.StartsWith("Send"))
        {
            Assert.Equal(SendAckErrors.InvalidRequest, Assert.IsType<SendAck>(result).Error);
        }
    }

    [Fact]
    public async Task ALongEmojiSequence_IsAccepted()
    {
        GivenCount(1);

        // Two people kissing with skin tones: 15 UTF-16 units, offered by the web picker.
        await InvokeAsync("AddReaction", ["m1", "\U0001F469\U0001F3FB\u200D\u2764\uFE0F\u200D\U0001F48B\u200D\U0001F468\U0001F3FF"]);

        Assert.True(_reachedTheHub);
    }

    private void GivenCount(long count)
        => _counter.Setup(c => c.IncrementAsync(It.IsAny<string>(), It.IsAny<TimeSpan>())).ReturnsAsync(count);

    private async Task<object?> InvokeAsync(string method, object?[] arguments)
    {
        var context = new FakeHubCallerContext("caller", _user);
        using var hub = new ChatHub(null!, null!, null!, null!, null!, null!, null!, NullLogger<ChatHub>.Instance)
        {
            Context = context,
            Clients = _clients,
        };
        var invocation = new HubInvocationContext(
            context, Mock.Of<IServiceProvider>(), hub, typeof(ChatHub).GetMethod(method)!, arguments);
        return await new HubGuardFilter(_counter.Object, NullLogger<HubGuardFilter>.Instance)
            .InvokeMethodAsync(invocation, _ =>
            {
                _reachedTheHub = true;
                return ValueTask.FromResult<object?>(null);
            });
    }

    private static object?[] ValidArguments(string method) => method switch
    {
        "NotifyLogout" => [],
        "SendMessage" => [new SendMessageRequest { ConversationId = Guid.NewGuid(), Content = "hi", TempId = "client-1" }],
        "SendMediaMessage" => [Guid.NewGuid(), "/x", "image", null, null, null, "client-1"],
        "JoinGroup" or "LeaveGroup" or "MarkConversationAsRead" => [Guid.NewGuid()],
        "DeleteMessage" => ["m1", true],
        "TypingIndicator" => [Guid.NewGuid(), true],
        "MessageRead" => ["m1", Guid.NewGuid()],
        "ForwardMessages" => ["m1", new List<string> { "c1" }, null],
        "EditMessage" or "AddReaction" or "RemoveReaction" or "ForwardMessage" => ["m1", "x"],
        _ => throw new ArgumentException($"Add valid arguments for {method}."),
    };
}
