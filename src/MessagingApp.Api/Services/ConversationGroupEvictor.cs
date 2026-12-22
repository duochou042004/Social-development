using Microsoft.AspNetCore.SignalR;
using MessagingApp.Api.Hubs;

namespace MessagingApp.Api.Services;

// Takes every open connection of a user, on every API node, out of a conversation's
// SignalR group once the user has lost access to it (F-05, ADR-0004 point 2). Call it after
// the change is committed: ChatHub re-checks membership after joining a group, so a
// connection that joins at the same time is caught by one side or the other.
public sealed class ConversationGroupEvictor
{
    private readonly IHubContext<ChatHub> _hubContext;
    private readonly IConnectionRegistry _connectionRegistry;
    private readonly ILogger<ConversationGroupEvictor> _logger;

    public ConversationGroupEvictor(
        IHubContext<ChatHub> hubContext,
        IConnectionRegistry connectionRegistry,
        ILogger<ConversationGroupEvictor> logger)
    {
        _hubContext = hubContext;
        _connectionRegistry = connectionRegistry;
        _logger = logger;
    }

    // The Redis backplane waits 30 s for the node that holds a connection to acknowledge.
    // A crashed node never does, so stop waiting earlier; the request is already published.
    // Looking up the connections is bounded separately, by the Redis command timeout.
    public TimeSpan AckTimeout { get; init; } = TimeSpan.FromSeconds(5);

    // Never throws: the membership change is already committed and must be reported as done.
    public Task EvictAsync(Guid conversationId, IEnumerable<Guid> userIds)
        => Task.WhenAll(userIds.Select(async userId =>
        {
            var connectionIds = await _connectionRegistry.GetConnectionsAsync(userId);
            await Task.WhenAll(connectionIds.Select(connectionId => RemoveAsync(conversationId, connectionId)));
        }));

    private async Task RemoveAsync(Guid conversationId, string connectionId)
    {
        try
        {
            await _hubContext.Groups
                .RemoveFromGroupAsync(connectionId, ChatHub.GetSignalRGroupName(conversationId))
                .WaitAsync(AckTimeout);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Removing connection {ConnectionId} from conversation {ConversationId} was not confirmed",
                connectionId, conversationId);
        }
    }
}
