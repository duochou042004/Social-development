using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MessagingApp.Api.Models;

[Table("UserConversations")]
public class UserConversation
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public Guid Id { get; set; }

    [Required]
    public Guid UserId { get; set; }

    [Required]
    public Guid ConversationId { get; set; }

    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;

    public int UnreadCount { get; set; } = 0;

    public bool IsArchived { get; set; }

    public DateTime? ArchivedAt { get; set; }

    // Navigation properties
    [ForeignKey("UserId")]
    public User User { get; set; } = null!;

    [ForeignKey("ConversationId")]
    public Conversation Conversation { get; set; } = null!;
}
