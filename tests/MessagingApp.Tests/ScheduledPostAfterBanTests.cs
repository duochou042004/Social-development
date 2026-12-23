using MessagingApp.Api.Data;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Hubs;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using MessagingApp.Tests.Characterization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;
using static MessagingApp.Tests.Characterization.CharacterizationData;

namespace MessagingApp.Tests;

// D-49, D-56: a scheduled post is published only if its author may still post when it is due.
public class ScheduledPostAfterBanTests
{
    private readonly MessagingDbContext _db = CreateContext();
    private readonly InMemoryMessageStore _store = new();
    private readonly List<string?> _pushed = [];
    private readonly User _owner;
    private readonly Group _channel;
    private readonly UserGroup _admin;
    private readonly MessageService _messages;

    public ScheduledPostAfterBanTests()
    {
        _owner = AddUser(_db, "Owner");
        _channel = AddGroup(_db, _owner, type: "Channel", name: "News");
        _db.Channels.Add(new Channel { Id = _channel.Id });
        _admin = AddMember(_db, _channel, AddUser(_db, "Admin"), role: "Admin");
        AddMember(_db, _channel, AddUser(_db, "Reader"));
        _db.SaveChanges();

        var push = new Mock<IPushNotificationService>();
        push.Setup(p => p.SendToUsersAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<PushNotificationPayload>()))
            .Callback((IEnumerable<Guid> _, PushNotificationPayload payload) => _pushed.Add(payload.MessageId))
            .ReturnsAsync(1);
        _messages = new MessageService(_store.Context, _db, push.Object, NullLogger<MessageService>.Instance);
    }

    private async Task<string> ScheduleAsync(Guid authorId, int minutesAgo)
        => (await _messages.CreateScheduledMessageAsync(
            authorId,
            new SendMessageRequest { ConversationId = _channel.ConversationId, Content = "news" },
            DateTime.UtcNow.AddMinutes(-minutesAgo))).Id;

    private void SetBanned(bool isBanned)
    {
        _admin.IsBanned = isBanned;
        _db.SaveChanges();
    }

    [Fact]
    public async Task ThePostOfABannedAuthor_StaysHiddenAndIsNotDueAgain()
    {
        var post = await ScheduleAsync(_admin.UserId, minutesAgo: 1);
        SetBanned(true);

        Assert.False(await _messages.PublishScheduledMessageAsync(post));

        Assert.True(_store.Get(post).IsScheduled);
        Assert.Empty(_pushed);
        Assert.Empty(await _messages.GetDueScheduledMessagesAsync());

        // A later unban does not bring the refused post back.
        SetBanned(false);
        Assert.Empty(await _messages.GetDueScheduledMessagesAsync());
    }

    [Theory]
    [InlineData("demoted")]
    [InlineData("removed")]
    [InlineData("pending")]
    public async Task ThePostOfAnAuthorWhoMayNoLongerPost_IsCanceled(string change)
    {
        var post = await ScheduleAsync(_admin.UserId, minutesAgo: 1);
        if (change == "demoted") _admin.Role = "Member";
        if (change == "pending") _admin.IsApproved = false;
        if (change == "removed") _db.UserGroups.Remove(_admin);
        // The role in another channel does not count.
        AddMember(_db, AddGroup(_db, _owner, type: "Channel", name: "Other"), _db.Users.Single(u => u.Id == _admin.UserId), role: "Admin");
        _db.SaveChanges();

        Assert.False(await _messages.PublishScheduledMessageAsync(post));

        Assert.True(_store.Get(post).IsScheduled);
        Assert.Empty(_pushed);
        Assert.Empty(await _messages.GetDueScheduledMessagesAsync());
    }

    [Fact]
    public async Task ABanInAnotherChannel_DoesNotStopThePost()
    {
        var other = AddGroup(_db, _owner, type: "Channel", name: "Other");
        AddMember(_db, other, _db.Users.Single(u => u.Id == _admin.UserId), role: "Admin", isBanned: true);
        var post = await ScheduleAsync(_admin.UserId, minutesAgo: 1);

        Assert.True(await _messages.PublishScheduledMessageAsync(post));
        Assert.Equal([post], _pushed);
    }

    [Fact]
    public async Task TheScheduler_SkipsTheBannedAuthorAndPublishesTheNextPost()
    {
        var refused = await ScheduleAsync(_admin.UserId, minutesAgo: 2);
        var allowed = await ScheduleAsync(_owner.Id, minutesAgo: 1);
        SetBanned(true);

        var broadcast = new List<string>();
        var allowedSent = new TaskCompletionSource();
        var clients = new Mock<IClientProxy>();
        clients.Setup(c => c.SendCoreAsync("ChannelPostPublished", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
            .Returns((string _, object?[] args, CancellationToken _) =>
            {
                var id = ((MessageDto)args[1]!).Id;
                broadcast.Add(id);
                if (id == allowed) allowedSent.TrySetResult();
                return Task.CompletedTask;
            });
        var hub = new Mock<IHubContext<ChatHub>>();
        hub.Setup(h => h.Clients.Group($"conversation:{_channel.ConversationId}")).Returns(clients.Object);

        // Instances, so that the scope of the scheduler does not dispose them.
        await using var services = new ServiceCollection()
            .AddSingleton<IMessageService>(_messages)
            .AddSingleton(_db)
            .BuildServiceProvider();
        using var scheduler = new ChannelPostSchedulerHostedService(
            services.GetRequiredService<IServiceScopeFactory>(),
            hub.Object,
            NullLogger<ChannelPostSchedulerHostedService>.Instance);

        await scheduler.StartAsync(CancellationToken.None);
        await allowedSent.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await scheduler.StopAsync(CancellationToken.None);

        Assert.Equal([allowed], broadcast);
        Assert.Equal([allowed], _pushed);
        Assert.Equal(1, _db.Channels.Single(c => c.Id == _channel.Id).PostCount);
        Assert.True(_store.Get(refused).IsScheduled);
        Assert.False(_store.Get(allowed).IsScheduled);
    }
}
