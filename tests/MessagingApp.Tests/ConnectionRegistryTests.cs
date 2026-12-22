using System.Security.Claims;
using MessagingApp.Api.Services;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MessagingApp.Tests;

// T3.2 (F-08, ADR-0004): presence is a set of connections per user; a disconnect
// removes only its own connection.
public class ConnectionRegistryTests
{
    [Fact]
    public async Task GetConnections_ListsOnlyTheUsersOpenConnections()
    {
        IConnectionRegistry registry = new ConnectionRegistry();
        var user = Guid.NewGuid();
        await registry.AddConnectionAsync(user, "phone");
        await registry.AddConnectionAsync(user, "laptop");
        await registry.AddConnectionAsync(user, "closed");
        await registry.RemoveConnectionAsync(user, "closed");
        await registry.AddConnectionAsync(Guid.NewGuid(), "someone-else");

        Assert.Equal(["laptop", "phone"], (await registry.GetConnectionsAsync(user)).Order());
        Assert.Empty(await registry.GetConnectionsAsync(Guid.NewGuid()));
    }

    [Fact]
    public void Unknown_User_IsOffline()
    {
        var registry = new ConnectionRegistry();

        Assert.False(registry.IsOnline(Guid.NewGuid()));
        Assert.False(registry.RemoveConnection(Guid.NewGuid(), "conn-1"));
    }

    [Fact]
    public void AddConnection_MakesUserOnline()
    {
        var registry = new ConnectionRegistry();
        var user = Guid.NewGuid();

        registry.AddConnection(user, "conn-1");

        Assert.True(registry.IsOnline(user));
    }

    [Fact]
    public void SecondConnection_DoesNotReplaceTheFirst()
    {
        var registry = new ConnectionRegistry();
        var user = Guid.NewGuid();
        registry.AddConnection(user, "tab-1");
        registry.AddConnection(user, "tab-2");

        Assert.True(registry.RemoveConnection(user, "tab-2"));

        Assert.True(registry.IsOnline(user));
    }

    [Fact]
    public void OldConnectionDisconnectingAfterANewOne_KeepsTheUserOnline()
    {
        var registry = new ConnectionRegistry();
        var user = Guid.NewGuid();
        registry.AddConnection(user, "old");
        registry.AddConnection(user, "new");

        registry.RemoveConnection(user, "old");

        Assert.True(registry.IsOnline(user));
        Assert.True(registry.RemoveConnection(user, "new"));
        Assert.False(registry.IsOnline(user));
    }

    [Fact]
    public void RemovingAnUnknownConnection_LeavesTheUserOnline()
    {
        var registry = new ConnectionRegistry();
        var user = Guid.NewGuid();
        registry.AddConnection(user, "conn-1");

        Assert.False(registry.RemoveConnection(user, "conn-other"));

        Assert.True(registry.IsOnline(user));
    }

    [Fact]
    public void Connections_AreTrackedPerUser()
    {
        var registry = new ConnectionRegistry();
        var alice = Guid.NewGuid();
        var bob = Guid.NewGuid();
        registry.AddConnection(alice, "conn-1");

        Assert.False(registry.RemoveConnection(bob, "conn-1"));

        Assert.True(registry.IsOnline(alice));
        Assert.False(registry.IsOnline(bob));
    }

    [Fact]
    public async Task ConcurrentAddAndRemove_OnOneUser_EndsConsistent()
    {
        var registry = new ConnectionRegistry();
        var user = Guid.NewGuid();
        registry.AddConnection(user, "keep");

        await Task.WhenAll(Enumerable.Range(0, 200).Select(i => Task.Run(() =>
        {
            registry.AddConnection(user, $"c{i}");
            registry.RemoveConnection(user, $"c{i}");
        })));

        Assert.True(registry.IsOnline(user));
        Assert.True(registry.RemoveConnection(user, "keep"));
        Assert.False(registry.IsOnline(user));
    }
}

public class NameIdentifierUserIdProviderTests
{
    private static string? UserIdOf(params Claim[] claims)
        => new NameIdentifierUserIdProvider().GetUserId(Connection(new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"))));

    [Fact]
    public void ReturnsTheNameIdentifierAsTheGuidStringUsedForClientsUser()
    {
        var id = Guid.NewGuid();

        Assert.Equal(id.ToString(), UserIdOf(new Claim(ClaimTypes.NameIdentifier, id.ToString("D").ToUpperInvariant())));
    }

    [Fact]
    public void MissingOrInvalidClaim_HasNoUserId()
    {
        Assert.Null(UserIdOf());
        Assert.Null(UserIdOf(new Claim(ClaimTypes.NameIdentifier, "not-a-guid")));
        Assert.Null(UserIdOf(new Claim("sub", Guid.NewGuid().ToString())));
    }

    private static HubConnectionContext Connection(ClaimsPrincipal user)
    {
        var connection = new DefaultConnectionContext("conn-1") { User = user };
        return new HubConnectionContext(connection, new HubConnectionContextOptions(), NullLoggerFactory.Instance);
    }
}
