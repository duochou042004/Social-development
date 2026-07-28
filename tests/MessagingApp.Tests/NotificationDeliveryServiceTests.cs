using System.Net;
using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MessagingApp.Tests;

public class NotificationDeliveryServiceTests
{
    [Fact]
    public async Task OfflineUser_GetsWebPushAndStaleSubscriptionsAreRemoved()
    {
        await using var context = CreateContext();
        var user = WebPushSubscriptionServiceTests.NewUser("push");
        context.Users.Add(user);
        context.WebPushSubscriptions.AddRange(
            NewSubscription(user.Id, "success"),
            NewSubscription(user.Id, "stale"));
        await context.SaveChangesAsync();
        var email = new RecordingEmailSender();
        var service = CreateService(
            context,
            new OutcomeWebPushSender(endpoint =>
                endpoint.Contains("stale", StringComparison.Ordinal)
                    ? HttpStatusCode.Gone
                    : null),
            email);

        var result = await service.DeliverAsync(
            user.Id,
            NewPayload(),
            messageCount: 1);

        Assert.Equal(1, result.PushesSent);
        Assert.Equal(1, result.StaleSubscriptionsRemoved);
        Assert.False(result.EmailFallbackSent);
        Assert.False(email.NotificationSent);
        var remaining = Assert.Single(context.WebPushSubscriptions);
        Assert.Contains("success", remaining.Endpoint);
    }

    [Fact]
    public async Task FailedWebPush_FallsBackToAggregatedEmailAndKeepsSubscription()
    {
        await using var context = CreateContext();
        var user = WebPushSubscriptionServiceTests.NewUser("fallback");
        context.Users.Add(user);
        context.WebPushSubscriptions.Add(NewSubscription(user.Id, "transient"));
        await context.SaveChangesAsync();
        var email = new RecordingEmailSender();
        var service = CreateService(
            context,
            new OutcomeWebPushSender(_ =>
                HttpStatusCode.ServiceUnavailable),
            email);

        var result = await service.DeliverAsync(
            user.Id,
            NewPayload(),
            messageCount: 3);

        Assert.Equal(0, result.PushesSent);
        Assert.Equal(0, result.StaleSubscriptionsRemoved);
        Assert.True(result.EmailFallbackSent);
        Assert.Equal(
            "3 new messages: Hello from the test",
            email.LastBody);
        Assert.Single(context.WebPushSubscriptions);
    }

    [Fact]
    public async Task OnlineUser_DoesNotReceiveDuplicatePushOrEmail()
    {
        await using var context = CreateContext();
        var user = WebPushSubscriptionServiceTests.NewUser("online");
        context.Users.Add(user);
        context.WebPushSubscriptions.Add(NewSubscription(user.Id, "online"));
        await context.SaveChangesAsync();
        var registry = new ConnectionRegistry();
        registry.SetConnection(user.Id, "connection-1");
        var sender = new OutcomeWebPushSender(_ => null);
        var email = new RecordingEmailSender();
        var service = CreateService(context, sender, email, registry);

        var result = await service.DeliverAsync(
            user.Id,
            NewPayload(),
            messageCount: 1);

        Assert.True(result.SkippedOnline);
        Assert.Equal(0, sender.Calls);
        Assert.False(email.NotificationSent);
    }

    private static MessagingDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<MessagingDbContext>()
            .UseInMemoryDatabase($"notification-delivery-{Guid.NewGuid():N}")
            .Options;
        return new MessagingDbContext(options);
    }

    private static NotificationDeliveryService CreateService(
        MessagingDbContext context,
        IWebPushSender sender,
        IEmailSender email,
        IConnectionRegistry? registry = null)
        => new(
            context,
            registry ?? new ConnectionRegistry(),
            sender,
            email,
            NullLogger<NotificationDeliveryService>.Instance);

    private static WebPushSubscription NewSubscription(
        Guid userId,
        string suffix)
    {
        var endpoint =
            $"https://fcm.googleapis.com/fcm/send/{suffix}-{Guid.NewGuid():N}";
        return new WebPushSubscription
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Endpoint = endpoint,
            EndpointHash =
                WebPushSubscriptionService.HashEndpoint(endpoint),
            P256dh = "p256dh",
            Auth = "auth",
            DeviceName = "Test browser",
        };
    }

    private static PushNotificationPayload NewPayload()
        => new()
        {
            Title = "Sender",
            Body = "Hello from the test",
            ConversationId = Guid.NewGuid(),
            MessageId = "message-1",
            Tag = "conversation",
        };

    private sealed class OutcomeWebPushSender : IWebPushSender
    {
        private readonly Func<string, HttpStatusCode?> _outcome;

        public OutcomeWebPushSender(Func<string, HttpStatusCode?> outcome)
        {
            _outcome = outcome;
        }

        public int Calls { get; private set; }

        public Task SendAsync(
            WebPushSubscription subscription,
            string payload,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            var status = _outcome(subscription.Endpoint);
            if (status != null)
            {
                throw new WebPushDeliveryException(
                    status,
                    new HttpRequestException());
            }
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingEmailSender : IEmailSender
    {
        public bool NotificationSent { get; private set; }
        public string? LastBody { get; private set; }

        public Task<bool> SendOtpEmailAsync(string toEmail, string otp)
            => Task.FromResult(true);

        public Task<bool> SendNotificationEmailAsync(
            string toEmail,
            string title,
            string body)
        {
            NotificationSent = true;
            LastBody = body;
            return Task.FromResult(true);
        }
    }
}
