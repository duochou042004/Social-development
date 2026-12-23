using System.Security.Claims;
using MessagingApp.Api.Hubs;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;

namespace MessagingApp.Tests.Characterization;

// Recording stand-ins for the SignalR plumbing a Hub instance uses (Clients, Groups,
// Context), so ChatHub methods can be called directly in characterization tests
// (T1.3, F-21). Every SendAsync is captured with its target and arguments.
internal sealed record HubSend(string Target, string Method, object?[] Args)
{
    public object? Arg(int index = 0) => Args[index];
}

internal sealed class RecordingHubClients : IHubCallerClients, IHubClients
{
    private readonly string _callerConnectionId;

    public RecordingHubClients(string callerConnectionId)
    {
        _callerConnectionId = callerConnectionId;
    }

    public List<HubSend> Sends { get; } = new();

    // Connection ids whose sends throw, to model a stale connection.
    public HashSet<string> FailingConnections { get; } = new();

    public IEnumerable<HubSend> To(string target) => Sends.Where(s => s.Target == target);

    public IEnumerable<HubSend> Method(string method) => Sends.Where(s => s.Method == method);

    public ISingleClientProxy Caller => Proxy("caller");

    public IClientProxy Others => Proxy("others");

    public IClientProxy All => Proxy("all");

    IClientProxy IHubCallerClients<IClientProxy>.Caller => Caller;

    public ISingleClientProxy Client(string connectionId) => Proxy($"client:{connectionId}", connectionId);

    IClientProxy IHubClients<IClientProxy>.Client(string connectionId) => Client(connectionId);

    public IClientProxy OthersInGroup(string groupName) => Proxy($"othersInGroup:{groupName}");

    public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => Proxy("allExcept");

    public IClientProxy Clients(IReadOnlyList<string> connectionIds) => Proxy("clients");

    public IClientProxy Group(string groupName) => Proxy($"group:{groupName}");

    public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds)
        => Proxy($"groupExcept:{groupName}");

    public IClientProxy Groups(IReadOnlyList<string> groupNames) => Proxy("groups");

    public IClientProxy User(string userId) => Proxy($"user:{userId}");

    public IClientProxy Users(IReadOnlyList<string> userIds) => Proxy("users");

    private RecordingProxy Proxy(string target, string? connectionId = null)
        => new(this, target, connectionId ?? (target == "caller" ? _callerConnectionId : null));

    private sealed class RecordingProxy : ISingleClientProxy
    {
        private readonly RecordingHubClients _owner;
        private readonly string _target;
        private readonly string? _connectionId;

        public RecordingProxy(RecordingHubClients owner, string target, string? connectionId)
        {
            _owner = owner;
            _target = target;
            _connectionId = connectionId;
        }

        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
        {
            if (_target != "caller" && _owner.FailingConnections.Contains(_connectionId ?? _target))
            {
                throw new IOException($"Connection {_connectionId ?? _target} is gone.");
            }

            _owner.Sends.Add(new HubSend(_target, method, args));
            return Task.CompletedTask;
        }

        public Task<T> InvokeCoreAsync<T>(string method, object?[] args, CancellationToken cancellationToken)
            => throw new NotSupportedException("Client results are not used by ChatHub.");
    }
}

internal sealed class RecordingGroupManager : IGroupManager
{
    private readonly Dictionary<string, HashSet<string>> _groups = new();

    // Runs once, just before the next add, to model a change racing a join.
    public Func<Task>? BeforeNextAdd { get; set; }

    public bool Contains(string groupName, string connectionId)
        => _groups.TryGetValue(groupName, out var members) && members.Contains(connectionId);

    public async Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
    {
        if (BeforeNextAdd is { } beforeAdd)
        {
            BeforeNextAdd = null;
            await beforeAdd();
        }

        if (!_groups.TryGetValue(groupName, out var members))
        {
            members = new HashSet<string>();
            _groups[groupName] = members;
        }

        members.Add(connectionId);
    }

    public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
    {
        if (_groups.TryGetValue(groupName, out var members))
        {
            members.Remove(connectionId);
        }

        return Task.CompletedTask;
    }
}

// IHubContext for code outside a hub call; without clients, only group membership may change.
internal sealed class RecordingHubContext(IGroupManager groups, IHubClients? clients = null) : IHubContext<ChatHub>
{
    public IHubClients Clients => clients ?? throw new NotSupportedException("Only Groups is used.");

    public IGroupManager Groups { get; } = groups;
}

internal sealed class FakeHubCallerContext : HubCallerContext
{
    public FakeHubCallerContext(string connectionId, Guid? userId)
    {
        ConnectionId = connectionId;
        User = new ClaimsPrincipal(userId.HasValue
            ? new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString()) }, "Test")
            : new ClaimsIdentity());
        UserIdentifier = userId?.ToString();
    }

    public override string ConnectionId { get; }

    public override string? UserIdentifier { get; }

    public override ClaimsPrincipal? User { get; }

    public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();

    public override IFeatureCollection Features { get; } = new FeatureCollection();

    public override CancellationToken ConnectionAborted => CancellationToken.None;

    public override void Abort()
    {
    }
}
