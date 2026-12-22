using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;

namespace MessagingApp.Api.Services;

// Presence: the set of open SignalR connections per user (F-08, ADR-0004). Routing
// goes through Clients.User, so this only answers "is the user online". A user stays
// online until the last of their connections disconnects. Registered as a singleton;
// safe for concurrent access. RedisConnectionRegistry shares presence between API nodes
// when Redis is configured; ConnectionRegistry is the single-node default.
public interface IConnectionRegistry
{
    Task AddConnectionAsync(Guid userId, string connectionId);

    // Removes only this connection; returns false when it was not registered.
    Task<bool> RemoveConnectionAsync(Guid userId, string connectionId);

    Task<bool> IsOnlineAsync(Guid userId);

    // The user's connection IDs on every node; may include connections of a crashed node.
    Task<IReadOnlyCollection<string>> GetConnectionsAsync(Guid userId);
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

    public bool Contains(Guid userId, string connectionId)
    {
        lock (_lock)
        {
            return _connections.TryGetValue(userId, out var set) && set.Contains(connectionId);
        }
    }

    public string[] GetConnections(Guid userId)
    {
        lock (_lock)
        {
            return _connections.TryGetValue(userId, out var set) ? set.ToArray() : [];
        }
    }

    public Dictionary<Guid, string[]> Snapshot()
    {
        lock (_lock)
        {
            return _connections.ToDictionary(user => user.Key, user => user.Value.ToArray());
        }
    }

    Task IConnectionRegistry.AddConnectionAsync(Guid userId, string connectionId)
    {
        AddConnection(userId, connectionId);
        return Task.CompletedTask;
    }

    Task<bool> IConnectionRegistry.RemoveConnectionAsync(Guid userId, string connectionId)
        => Task.FromResult(RemoveConnection(userId, connectionId));

    Task<bool> IConnectionRegistry.IsOnlineAsync(Guid userId)
        => Task.FromResult(IsOnline(userId));

    Task<IReadOnlyCollection<string>> IConnectionRegistry.GetConnectionsAsync(Guid userId)
        => Task.FromResult<IReadOnlyCollection<string>>(GetConnections(userId));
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
