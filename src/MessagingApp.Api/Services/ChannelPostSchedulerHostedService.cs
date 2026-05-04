using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using MessagingApp.Api.Data;
using MessagingApp.Api.Hubs;

namespace MessagingApp.Api.Services;

/// <summary>
/// Polls Mongo every 30 seconds for messages whose <c>ScheduledAt</c> has elapsed,
/// publishes them (clears IsScheduled, bumps channel counters) and broadcasts the
/// post to subscribers over SignalR. Equivalent to Telegram channel scheduled posts.
/// </summary>
public class ChannelPostSchedulerHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHubContext<ChatHub> _hubContext;
    private readonly ILogger<ChannelPostSchedulerHostedService> _logger;

    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(30);

    public ChannelPostSchedulerHostedService(
        IServiceScopeFactory scopeFactory,
        IHubContext<ChatHub> hubContext,
        ILogger<ChannelPostSchedulerHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _hubContext = hubContext;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("ChannelPostScheduler started, poll interval {Interval}s", PollInterval.TotalSeconds);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PublishDueAsync(stoppingToken);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed publishing scheduled posts");
            }

            try
            {
                await Task.Delay(PollInterval, stoppingToken);
            }
            catch (TaskCanceledException) { break; }
        }
    }

    private async Task PublishDueAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var messageService = scope.ServiceProvider.GetRequiredService<IMessageService>();
        var db = scope.ServiceProvider.GetRequiredService<MessagingDbContext>();

        var due = await messageService.GetDueScheduledMessagesAsync();
        if (due.Count == 0) return;

        foreach (var post in due)
        {
            ct.ThrowIfCancellationRequested();

            var published = await messageService.PublishScheduledMessageAsync(post.Id);
            if (!published) continue;

            // Bump channel counters if applicable
            if (post.GroupId.HasValue)
            {
                var channel = await db.Channels.FirstOrDefaultAsync(c => c.Id == post.GroupId.Value, ct);
                if (channel != null)
                {
                    channel.PostCount++;
                    channel.LastPostAt = DateTime.UtcNow;
                    await db.SaveChangesAsync(ct);
                }
            }

            // Mark as published in the DTO so the broadcast payload reflects reality
            post.IsScheduled = false;
            post.Status = "sent";
            post.CreatedAt = DateTime.UtcNow;

            await _hubContext.Clients
                .Group($"conversation:{post.ConversationId}")
                .SendAsync("ChannelPostPublished", post.ConversationId, post, ct);

            _logger.LogInformation("Published scheduled post {MessageId} to conversation {ConversationId}", post.Id, post.ConversationId);
        }
    }
}
