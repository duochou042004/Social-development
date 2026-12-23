using System.ComponentModel.DataAnnotations;
using System.Reflection;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Services;
using Microsoft.AspNetCore.SignalR;

namespace MessagingApp.Api.Hubs;

// Limits and validates every client call of ChatHub (F-13): SignalR applies neither the HTTP
// rate limits nor DataAnnotations. Limits are per user, over all connections and nodes.
public sealed class HubGuardFilter : IHubFilter
{
    internal sealed record Limit(string Name, int Max, TimeSpan Window);

    // Short window: the web client's queue retries a refused send for 7.5 seconds or more.
    internal static readonly Limit Sends = new("send", 20, TimeSpan.FromSeconds(5));
    // One call can post to many conversations.
    internal static readonly Limit Forwards = new("forward", 10, TimeSpan.FromMinutes(1));
    // A reconnect can deliver 500 pending messages, and the client reports each one it shows.
    internal static readonly Limit Reads = new("read", 1000, TimeSpan.FromMinutes(1));
    // The web client joins every group again on each reload of its conversation list.
    internal static readonly Limit Joins = new("join", 1000, TimeSpan.FromSeconds(10));
    internal static readonly Limit Others = new("other", 200, TimeSpan.FromSeconds(10));

    private readonly IAttemptCounter _counter;
    private readonly ILogger<HubGuardFilter> _logger;

    public HubGuardFilter(IAttemptCounter counter, ILogger<HubGuardFilter> logger)
    {
        _counter = counter;
        _logger = logger;
    }

    internal static Limit LimitFor(string method) => method switch
    {
        nameof(ChatHub.SendMessage) or nameof(ChatHub.SendMediaMessage) => Sends,
        nameof(ChatHub.ForwardMessage) or nameof(ChatHub.ForwardMessages) => Forwards,
        nameof(ChatHub.MessageRead) or nameof(ChatHub.MarkConversationAsRead) => Reads,
        nameof(ChatHub.JoinGroup) or nameof(ChatHub.LeaveGroup) => Joins,
        _ => Others,
    };

    public async ValueTask<object?> InvokeMethodAsync(
        HubInvocationContext invocationContext, Func<HubInvocationContext, ValueTask<object?>> next)
    {
        var user = invocationContext.Context.UserIdentifier ?? invocationContext.Context.ConnectionId;
        var limit = LimitFor(invocationContext.HubMethodName);
        var count = await _counter.IncrementAsync($"hub:{limit.Name}:{user}", limit.Window);
        if (count > limit.Max)
        {
            // Once per window, so a flood of calls does not become a flood of log lines.
            if (count == limit.Max + 1)
            {
                _logger.LogWarning("Hub limit {Limit} exceeded by user {UserId}", limit.Name, user);
            }

            // ServerError is the only code that clients retry.
            return await RefuseAsync(invocationContext, "Too many requests. Please slow down.", SendAckErrors.ServerError);
        }

        if (!IsValid(invocationContext))
        {
            return await RefuseAsync(invocationContext, "Invalid request", SendAckErrors.InvalidRequest);
        }

        return await next(invocationContext);
    }

    // Attributes on the hub method's parameters, and on the properties of a request object.
    private static bool IsValid(HubInvocationContext context)
    {
        var parameters = context.HubMethod.GetParameters();
        for (var i = 0; i < parameters.Length; i++)
        {
            var argument = context.HubMethodArguments[i];
            if (!parameters[i].GetCustomAttributes<ValidationAttribute>().All(a => a.IsValid(argument)))
            {
                return false;
            }

            if (argument is SendMessageRequest
                && !Validator.TryValidateObject(argument, new ValidationContext(argument), null, validateAllProperties: true))
            {
                return false;
            }
        }

        return true;
    }

    // Tells the caller in the way the method already reports its failures.
    private static async Task<object?> RefuseAsync(HubInvocationContext context, string message, string error)
    {
        if (context.HubMethodName is nameof(ChatHub.TypingIndicator)
            or nameof(ChatHub.MessageRead) or nameof(ChatHub.MarkConversationAsRead))
        {
            return null;
        }

        await context.Hub.Clients.Caller.SendAsync("MessageError", message);

        // The client message ID: in the request of SendMessage, the last argument of SendMediaMessage.
        return context.HubMethodName switch
        {
            nameof(ChatHub.SendMessage) => ChatHub.FailedAck((context.HubMethodArguments[0] as SendMessageRequest)?.TempId, error),
            nameof(ChatHub.SendMediaMessage) => ChatHub.FailedAck(context.HubMethodArguments[^1] as string, error),
            nameof(ChatHub.ForwardMessages) => new ForwardResult(message, context.HubMethodArguments[1] as List<string> ?? []),
            _ when context.HubMethod.ReturnType == typeof(Task<string>) => message,
            _ => null,
        };
    }
}
