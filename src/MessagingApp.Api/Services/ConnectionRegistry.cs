using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;

namespace MessagingApp.Api.Services;

// Presence: the set of open SignalR connections per user (F-08, ADR-0004). Routing
// goes through Clients.User, so this only answers "is the user online". A user stays
// online until the last of their connections disconnects. Registered as a singleton;
// safe for concurrent access.
// shortcut: process-local, so each API node sees only its own connections; T3.2b moves
// the set to Redis with a heartbeat TTL for multi-node presence.
public interface IConnectionRegistry
{
    void AddConnection(Guid userId, string connectionId);

    // Removes only this connection; returns false when it was not registered.
    bool RemoveConnection(Guid userId, string connectionId);

    bool IsOnline(Guid userId);
}

public class ConnectionRegistry : IConnectionRegistry
{
    private readonly Dictionary<Guid, HashSet<string>> _connections = new();
    private readonly object _lock = new();

    public void AddConnection(Guid userId, string connectionId)
    {
        lock (_lock)
        {
            if (!_connections.TryGetValue(userId, out var set))
            {
                _connections[userId] = set = new HashSet<string>(StringComparer.Ordinal);
            }

            set.Add(connectionId);
        }
    }

    public bool RemoveConnection(Guid userId, string connectionId)
    {
        lock (_lock)
        {
            if (!_connections.TryGetValue(userId, out var set) || !set.Remove(connectionId))
            {
                return false;
            }

            if (set.Count == 0)
            {
                _connections.Remove(userId);
            }

            return true;
        }
    }

    public bool IsOnline(Guid userId)
    {
        lock (_lock)
        {
            return _connections.ContainsKey(userId);
        }
    }
}

// SignalR user id for Clients.User: the NameIdentifier claim (the user's Guid), written
// in the same "D" form as userId.ToString() so lookups match on every node.
public class NameIdentifierUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection)
        => Guid.TryParse(connection.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId)
            ? userId.ToString()
            : null;
}
