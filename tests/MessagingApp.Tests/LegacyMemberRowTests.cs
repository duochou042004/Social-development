using MessagingApp.Api.Data;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Hubs;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using MessagingApp.Tests.Characterization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;
using static MessagingApp.Tests.Characterization.CharacterizationData;

namespace MessagingApp.Tests;

// F-34, F-35: a conversation row left next to a banned or pending member row gives nothing. New rows of
// this kind are no longer written, so the tests add them by hand.
public class LegacyMemberRowTests
{
    private readonly MessagingDbContext _db = CreateContext();
    private readonly InMemoryMessageStore _store = new();
    private readonly RecordingHubClients _clients = new("conn");
    private readonly RecordingGroupManager _signalRGroups = new();
    private readonly ConnectionRegistry _registry = new();
    private readonly User _owner;
    private readonly User _member;
    private readonly User _leftover;

    public LegacyMemberRowTests()
    {
        _owner = AddUser(_db, "Olivia");
        _member = AddUser(_db, "Mia");
        _leftover = AddUser(_db, "Lena");
    }

    private MessageService Messages
        => new(_store.Context, _db, Mock.Of<IPushNotificationService>(), NullLogger<MessageService>.Instance);

    private ConversationService Conversations => new(_db, Messages, NullLogger<ConversationService>.Instance);

    private MessageDeliveryService Delivery
        => new(Messages, Conversations, _registry, NullLogger<MessageDeliveryService>.Instance);

    private ChatHub Hub(User user) => new(
        Messages, Conversations, Mock.Of<IUserService>(), Mock.Of<IGroupService>(), _db, _registry, Delivery, NullLogger<ChatHub>.Instance)
    {
        Context = new FakeHubCallerContext("conn", user.Id),
        Clients = _clients,
        Groups = _signalRGroups,
    };

    private Group GivenLeftoverRow(string type, bool isBanned, bool isApproved)
    {
        var group = AddGroup(_db, _owner, type: type);
        if (type == "Channel") _db.Channels.Add(new Channel { Id = group.Id });
        AddMember(_db, group, _member);
        AddMember(_db, group, _leftover, isBanned: isBanned, isApproved: isApproved);
        AddConversationRow(_db, group, _leftover);
        return group;
    }

    internal static void AddConversationRow(MessagingDbContext db, Group group, User user)
    {
        db.UserConversations.Add(new UserConversation { UserId = user.Id, ConversationId = group.ConversationId });
        db.SaveChanges();
    }

    [Theory]
    [InlineData("Group", true, true)]
    [InlineData("Group", true, false)]
    [InlineData("Group", false, false)]
    [InlineData("Channel", true, true)]
    [InlineData("Channel", false, false)]
    public async Task ALeftoverRow_GivesNoEntryNoMissedMessagesAndNoLiveEvents(string type, bool isBanned, bool isApproved)
    {
        var group = GivenLeftoverRow(type, isBanned, isApproved);
        _store.Seed(NewMessage(group.ConversationId, _owner.Id, "secret"));

        await AssertRowGivesNothingAsync(group);

        // Live events go to the participants.
        var conversation = await Conversations.GetConversationByIdAsync(group.ConversationId, _owner.Id);
        Assert.Equal(new[] { _owner.Id, _member.Id }.Order(), conversation!.Participants.Select(p => p.Id).Order());
        await Hub(_owner).SendMessage(new SendMessageRequest { ConversationId = group.ConversationId, Content = "new" });
        Assert.Empty(_clients.To($"user:{_leftover.Id}"));
        Assert.Equal(0, _db.UserConversations.AsNoTracking().Single(uc => uc.UserId == _leftover.Id).UnreadCount);
    }

    // Rejecting deletes the member row but not the conversation row.
    [Theory]
    [InlineData("Group", false)]
    [InlineData("Group", true)]
    [InlineData("Channel", false)]
    public async Task ALeftoverRow_GivesNothingAfterTheMemberIsRejected(string type, bool isBanned)
    {
        var group = GivenLeftoverRow(type, isBanned, isApproved: false);
        _store.Seed(NewMessage(group.ConversationId, _owner.Id, "secret"));
        var evictor = new ConversationGroupEvictor(
            new RecordingHubContext(_signalRGroups), _registry, NullLogger<ConversationGroupEvictor>.Instance);
        var groups = new GroupService(_db, Messages, evictor, NullLogger<GroupService>.Instance);

        Assert.True(await groups.RejectPendingMemberAsync(group.Id, _owner.Id, _leftover.Id));

        Assert.False(_db.UserGroups.Any(ug => ug.UserId == _leftover.Id));
        await AssertRowGivesNothingAsync(group);
    }

    private async Task AssertRowGivesNothingAsync(Group group)
    {
        // The entry is also the check in front of message search and of every hub command.
        Assert.Null(await Conversations.GetConversationByIdAsync(group.ConversationId, _leftover.Id));
        Assert.Empty(await Conversations.GetUserConversationsAsync(_leftover.Id));
        Assert.Empty(await Messages.GetPendingMessagesForUserAsync(_leftover.Id));

        await Hub(_leftover).OnConnectedAsync();
        Assert.False(_signalRGroups.Contains(ChatHub.GetSignalRGroupName(group.ConversationId), "conn"));
        Assert.Empty(_clients.Method("ReceiveMessage"));
    }

    [Theory]
    [InlineData("Group")]
    [InlineData("Channel")]
    public async Task AMemberInGoodStanding_KeepsEverything(string type)
    {
        var group = GivenLeftoverRow(type, isBanned: true, isApproved: true);
        _store.Seed(NewMessage(group.ConversationId, _owner.Id, "news"));

        await AssertHasAccessAsync(_member, group.ConversationId);
    }

    // As in CanAccessConversationAsync: the subscription counts for a pending member, not for a banned one.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task APendingMemberWhoIsSubscribed_ReadsAsASubscriber_ButABanOverridesIt(bool isBanned, bool hasAccess)
    {
        var channel = GivenLeftoverRow("Channel", isBanned, isApproved: false);
        _db.UserChannels.Add(new UserChannel { ChannelId = channel.Id, UserId = _leftover.Id });
        _db.SaveChanges();
        _store.Seed(NewMessage(channel.ConversationId, _owner.Id, "news"));

        Assert.Equal(hasAccess, await Messages.CanAccessConversationAsync(_leftover.Id, channel.ConversationId));
        if (hasAccess)
        {
            await AssertHasAccessAsync(_leftover, channel.ConversationId);
        }
        else
        {
            Assert.Null(await Conversations.GetConversationByIdAsync(channel.ConversationId, _leftover.Id));
        }
    }

    [Fact]
    public async Task ASubscriberWithoutAMemberRow_AndAOneToOneConversation_KeepEverything()
    {
        var channel = GivenLeftoverRow("Channel", isBanned: true, isApproved: true);
        var subscriber = AddUser(_db, "Sam");
        _db.UserChannels.Add(new UserChannel { ChannelId = channel.Id, UserId = subscriber.Id });
        AddConversationRow(_db, channel, subscriber);
        _store.Seed(NewMessage(channel.ConversationId, _owner.Id, "news"));
        await AssertHasAccessAsync(subscriber, channel.ConversationId);

        // Banned in the channel, but the direct conversation with its owner stays.
        var direct = AddOneToOne(_db, _owner, _leftover);
        _store.Seed(NewMessage(direct.Id, _owner.Id, "hello"));
        await AssertHasAccessAsync(_leftover, direct.Id);
    }

    // The row must not be added twice, which the unique index refuses, and counts as a new one.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ALeftoverRow_IsRenewed_WhenTheRejectedUserIsAddedOrJoinsAgain(bool byInvite)
    {
        var group = GivenLeftoverRow("Group", isBanned: false, isApproved: false);
        var row = AgeRow(_db, group, _leftover);
        Assert.True(await Groups(_db).RejectPendingMemberAsync(group.Id, _owner.Id, _leftover.Id));

        await AddOrJoinAsync(_db, group, byInvite, _owner, _leftover);

        var renewed = RowOf(_db, group, _leftover);
        Assert.True(renewed.JoinedAt > row.JoinedAt);
        Assert.Equal((0, false, null), (renewed.UnreadCount, renewed.IsArchived, renewed.ArchivedAt));
        _store.Seed(NewMessage(group.ConversationId, _owner.Id, "news"));
        Assert.Contains(await Conversations.GetUserConversationsAsync(_leftover.Id), c => c.Id == group.ConversationId);
        Assert.True(await Messages.CanAccessConversationAsync(_leftover.Id, group.ConversationId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ASubscriber_KeepsTheRow_WhenBecomingAMember(bool byInvite)
    {
        var channel = GivenLeftoverRow("Channel", isBanned: true, isApproved: true);
        var subscriber = AddUser(_db, "Sam");
        _db.UserChannels.Add(new UserChannel { ChannelId = channel.Id, UserId = subscriber.Id });
        AddConversationRow(_db, channel, subscriber);
        var row = AgeRow(_db, channel, subscriber);

        await AddOrJoinAsync(_db, channel, byInvite, _owner, subscriber);

        var kept = RowOf(_db, channel, subscriber);
        Assert.Equal((row.Id, row.JoinedAt, 3, true), (kept.Id, kept.JoinedAt, kept.UnreadCount, kept.IsArchived));
    }

    private static GroupService Groups(MessagingDbContext db) => new(
        db,
        Mock.Of<IMessageService>(),
        new ConversationGroupEvictor(
            new RecordingHubContext(new RecordingGroupManager()), new ConnectionRegistry(), NullLogger<ConversationGroupEvictor>.Instance),
        NullLogger<GroupService>.Instance);

    internal static UserConversation RowOf(MessagingDbContext db, Group group, User user)
        => db.UserConversations.AsNoTracking().Single(uc => uc.ConversationId == group.ConversationId && uc.UserId == user.Id);

    internal static UserConversation AgeRow(MessagingDbContext db, Group group, User user)
    {
        var row = db.UserConversations.Single(uc => uc.ConversationId == group.ConversationId && uc.UserId == user.Id);
        row.JoinedAt = DateTime.UtcNow.AddDays(-30);
        row.UnreadCount = 3;
        row.IsArchived = true;
        row.ArchivedAt = DateTime.UtcNow.AddDays(-20);
        db.SaveChanges();
        return RowOf(db, group, user);
    }

    internal static async Task AddOrJoinAsync(MessagingDbContext db, Group group, bool byInvite, User owner, params User[] users)
    {
        if (!byInvite)
        {
            var request = new AddGroupMembersRequest { UserIds = users.Select(u => u.Id).ToList() };
            Assert.True(await Groups(db).AddMembersAsync(group.Id, owner.Id, request));
        }
        else
        {
            var link = await Groups(db).CreateInviteLinkAsync(group.Id, owner.Id, new CreateGroupInviteLinkRequest());
            foreach (var user in users) Assert.NotNull(await Groups(db).JoinByInviteAsync(link!.Token, user.Id));
        }

        Assert.All(users, user => Assert.True(db.UserGroups.AsNoTracking().Single(ug => ug.GroupId == group.Id && ug.UserId == user.Id).IsApproved));
    }

    private async Task AssertHasAccessAsync(User user, Guid conversationId)
    {
        var conversation = await Conversations.GetConversationByIdAsync(conversationId, user.Id);
        Assert.Contains(conversation!.Participants, p => p.Id == user.Id);
        Assert.Equal(conversationId, Assert.Single(await Conversations.GetUserConversationsAsync(user.Id)).Id);
        Assert.Single(await Messages.GetPendingMessagesForUserAsync(user.Id));
        await Hub(user).OnConnectedAsync();
        Assert.True(_signalRGroups.Contains(ChatHub.GetSignalRGroupName(conversationId), "conn"));
    }
}

// The count script and the filter on SQL Server, where the filter must translate.
public class LegacyMemberRowSqlTests : IAsyncLifetime
{
    private readonly string _databaseName = $"test_{Guid.NewGuid():N}";

    private MessagingDbContext Db() => new(new DbContextOptionsBuilder<MessagingDbContext>()
        .UseSqlServer(new SqlConnectionStringBuilder(SqlFactAttribute.ConnectionString) { InitialCatalog = _databaseName }.ConnectionString)
        .Options);

    public Task InitializeAsync() => Task.CompletedTask;

    // Only the database this test created.
    public async Task DisposeAsync()
    {
        if (string.IsNullOrWhiteSpace(SqlFactAttribute.ConnectionString)) return;
        using var db = Db();
        await db.Database.EnsureDeletedAsync();
    }

    private sealed record Counts(int BannedRows, int PendingRows, int RowsWithoutMember, int OwnersWithoutAccess);

    private static string Script()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder!.FullName, "MessagingApp.sln"))) folder = folder.Parent;
        return File.ReadAllText(Path.Combine(folder.FullName, "scripts", "count_legacy_member_rows.sql"));
    }

    [SqlFact]
    public async Task TheScriptCountsTheRowsThatTheFilterHides_AndChangesNothing()
    {
        using var db = Db();
        await db.Database.MigrateAsync();
        var owner = AddUser(db, "Olivia");
        var group = AddGroup(db, owner);
        var channel = AddGroup(db, owner, type: "Channel", name: "News");
        db.Channels.Add(new Channel { Id = channel.Id });
        User Leftover(string name, Group target, bool isBanned, bool isApproved)
        {
            var user = AddUser(db, name);
            AddMember(db, target, user, isBanned: isBanned, isApproved: isApproved);
            LegacyMemberRowTests.AddConversationRow(db, target, user);
            return user;
        }

        var banned = Leftover("Ben", group, isBanned: true, isApproved: true);
        var bannedPending = Leftover("Bo", channel, isBanned: true, isApproved: false);
        var pending = Leftover("Pia", group, isBanned: false, isApproved: false);
        var subscribed = Leftover("Sue", channel, isBanned: false, isApproved: false);
        db.UserChannels.Add(new UserChannel { ChannelId = channel.Id, UserId = subscribed.Id });
        // As after a rejected request, and a subscriber and a one-to-one conversation, which count as active.
        var rejected = AddUser(db, "Rob");
        LegacyMemberRowTests.AddConversationRow(db, group, rejected);
        var subscriber = AddUser(db, "Sam");
        LegacyMemberRowTests.AddConversationRow(db, channel, subscriber);
        db.UserChannels.Add(new UserChannel { ChannelId = channel.Id, UserId = subscriber.Id });
        AddOneToOne(db, owner, banned);
        // Pending and owner, but without a conversation row.
        var pendingOwner = AddUser(db, "Paul");
        AddMember(db, group, pendingOwner, isApproved: false);
        db.Groups.Single(g => g.Id == group.Id).OwnerId = pendingOwner.Id;
        AddMember(db, group, AddUser(db, "Mia"));
        await db.SaveChangesAsync();
        var before = await db.UserConversations.CountAsync();

        var counts = await db.Database.SqlQueryRaw<Counts>(Script()).ToListAsync();

        Assert.Equal(new Counts(2, 1, 1, 1), Assert.Single(counts));
        Assert.Equal(before, await db.UserConversations.CountAsync());
        var active = await db.ActiveUserConversations.Where(uc => uc.Conversation.Type != "OneToOne").Select(uc => uc.UserId).ToListAsync();
        Assert.Equal(before - 4, await db.ActiveUserConversations.CountAsync());
        Assert.DoesNotContain(active, id => id == banned.Id || id == bannedPending.Id || id == pending.Id || id == rejected.Id);
        Assert.Contains(subscribed.Id, active);
        Assert.Contains(subscriber.Id, active);
    }

    // EF InMemory does not enforce the unique index.
    [SqlFact]
    public async Task UsersWithAConversationRow_CanBeAddedWithOthers_AndCanJoinByInvite()
    {
        using var db = Db();
        await db.Database.MigrateAsync();
        var owner = AddUser(db, "Olivia");
        var group = AddGroup(db, owner);
        var channel = AddGroup(db, owner, type: "Channel", name: "News");
        db.Channels.Add(new Channel { Id = channel.Id });
        var rejected = AddUser(db, "Rob");
        var rejoining = AddUser(db, "Ria");
        var subscriber = AddUser(db, "Sam");
        var newcomer = AddUser(db, "Nia");
        LegacyMemberRowTests.AddConversationRow(db, group, rejected);
        LegacyMemberRowTests.AddConversationRow(db, group, rejoining);
        db.UserChannels.Add(new UserChannel { ChannelId = channel.Id, UserId = subscriber.Id });
        LegacyMemberRowTests.AddConversationRow(db, channel, subscriber);
        var old = LegacyMemberRowTests.AgeRow(db, group, rejected);

        await LegacyMemberRowTests.AddOrJoinAsync(db, group, byInvite: false, owner, rejected, newcomer);
        await LegacyMemberRowTests.AddOrJoinAsync(db, group, byInvite: true, owner, rejoining);
        await LegacyMemberRowTests.AddOrJoinAsync(db, channel, byInvite: false, owner, subscriber, newcomer);

        Assert.True(LegacyMemberRowTests.RowOf(db, group, rejected).JoinedAt > old.JoinedAt);
        Assert.Equal(6, await db.ActiveUserConversations.CountAsync(uc => uc.UserId != owner.Id || uc.ConversationId == group.ConversationId));
    }
}
