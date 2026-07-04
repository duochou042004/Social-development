using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace MessagingApp.Api.Services;

// Tracks which user is connected on which SignalR connection. Extracted from
// ChatHub so presence/routing is a single, testable responsibility (and shared
// with the notifier). Registered as a singleton; safe for concurrent access.
public interface IConnectionRegistry
{
    void SetConnection(Guid userId, string connectionId);
    bool TryGetConnection(Guid userId, [MaybeNullWhen(false)] out string connectionId);
    bool TryRemove(Guid userId, [MaybeNullWhen(false)] out string connectionId);
    bool IsOnline(Guid userId);
}

public class ConnectionRegistry : IConnectionRegistry
{
    private readonly ConcurrentDictionary<Guid, string> _connections = new();

    public void SetConnection(Guid userId, string connectionId) => _connections[userId] = connectionId;

    public bool TryGetConnection(Guid userId, [MaybeNullWhen(false)] out string connectionId) =>
        _connections.TryGetValue(userId, out connectionId);

    public bool TryRemove(Guid userId, [MaybeNullWhen(false)] out string connectionId) =>
        _connections.TryRemove(userId, out connectionId);

    public bool IsOnline(Guid userId) => _connections.ContainsKey(userId);
}
