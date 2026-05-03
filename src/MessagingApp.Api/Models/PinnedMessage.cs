namespace MessagingApp.Api.Models;

public class PinnedMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid GroupId { get; set; }
    public string MessageId { get; set; } = string.Empty;
    public Guid PinnedById { get; set; }
    public DateTime PinnedAt { get; set; } = DateTime.UtcNow;

    public Group Group { get; set; } = null!;
    public User PinnedBy { get; set; } = null!;
}
