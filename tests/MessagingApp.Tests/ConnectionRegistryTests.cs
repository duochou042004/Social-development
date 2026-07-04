using MessagingApp.Api.Services;
using Xunit;

namespace MessagingApp.Tests;

public class ConnectionRegistryTests
{
    [Fact]
    public void Unknown_User_IsOffline()
    {
        var registry = new ConnectionRegistry();
        Assert.False(registry.IsOnline(Guid.NewGuid()));
        Assert.False(registry.TryGetConnection(Guid.NewGuid(), out _));
    }

    [Fact]
    public void SetConnection_MakesUserOnline_AndRetrievable()
    {
        var registry = new ConnectionRegistry();
        var user = Guid.NewGuid();

        registry.SetConnection(user, "conn-1");

        Assert.True(registry.IsOnline(user));
        Assert.True(registry.TryGetConnection(user, out var conn));
        Assert.Equal("conn-1", conn);
    }

    [Fact]
    public void SetConnection_Overwrites_PreviousConnection()
    {
        var registry = new ConnectionRegistry();
        var user = Guid.NewGuid();

        registry.SetConnection(user, "conn-1");
        registry.SetConnection(user, "conn-2");

        registry.TryGetConnection(user, out var conn);
        Assert.Equal("conn-2", conn);
    }

    [Fact]
    public void TryRemove_TakesUserOffline_AndReturnsConnection()
    {
        var registry = new ConnectionRegistry();
        var user = Guid.NewGuid();
        registry.SetConnection(user, "conn-1");

        Assert.True(registry.TryRemove(user, out var removed));
        Assert.Equal("conn-1", removed);
        Assert.False(registry.IsOnline(user));
        Assert.False(registry.TryRemove(user, out _));
    }
}
