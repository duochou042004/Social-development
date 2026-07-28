using MessagingApp.Api.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace MessagingApp.Tests;

public class NotificationAggregationServiceTests
{
    [Fact]
    public async Task RapidMessages_AreDeliveredOnceWithLatestPayloadAndCount()
    {
        var delivery = new RecordingDeliveryService();
        await using var provider = new ServiceCollection()
            .AddScoped<INotificationDeliveryService>(_ => delivery)
            .BuildServiceProvider();
        var service = new AggregatingPushNotificationService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<AggregatingPushNotificationService>.Instance,
            TimeSpan.FromMilliseconds(20));
        var userId = Guid.NewGuid();
        var conversationId = Guid.NewGuid();

        for (var index = 1; index <= 3; index++)
        {
            await service.SendToUserAsync(
                userId,
                new PushNotificationPayload
                {
                    Title = "Sender",
                    Body = $"message {index}",
                    ConversationId = conversationId,
                });
        }

        var call = await delivery.Delivered.Task.WaitAsync(
            TimeSpan.FromSeconds(2));
        Assert.Equal(userId, call.UserId);
        Assert.Equal(3, call.MessageCount);
        Assert.Equal("message 3", call.Payload.Body);
        Assert.Equal(1, delivery.Calls);
    }

    private sealed class RecordingDeliveryService
        : INotificationDeliveryService
    {
        public TaskCompletionSource<DeliveryCall> Delivered { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int Calls { get; private set; }

        public Task<NotificationDeliveryResult> DeliverAsync(
            Guid userId,
            PushNotificationPayload payload,
            int messageCount)
        {
            Calls++;
            Delivered.TrySetResult(
                new DeliveryCall(userId, payload, messageCount));
            return Task.FromResult(
                new NotificationDeliveryResult(false, 1, 0, false));
        }
    }

    private sealed record DeliveryCall(
        Guid UserId,
        PushNotificationPayload Payload,
        int MessageCount);
}
