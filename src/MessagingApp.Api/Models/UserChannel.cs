namespace MessagingApp.Api.Models;

public class UserChannel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid ChannelId { get; set; }
    public DateTime SubscribedAt { get; set; } = DateTime.UtcNow;
    public string NotificationSetting { get; set; } = "All";
    public DateTime? MutedUntil { get; set; }

    public User User { get; set; } = null!;
    public Channel Channel { get; set; } = null!;
}
