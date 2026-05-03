namespace MessagingApp.Api.Models;

public class Channel
{
    public Guid Id { get; set; }
    public int SubscriberCount { get; set; }
    public int PostCount { get; set; }
    public string? Category { get; set; }
    public DateTime? LastPostAt { get; set; }

    public Group Group { get; set; } = null!;
    public ICollection<UserChannel> UserChannels { get; set; } = new List<UserChannel>();
}
