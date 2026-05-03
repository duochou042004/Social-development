using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MessagingApp.Api.Models;

[Table("Conversations")]
public class Conversation
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public Guid Id { get; set; }

    [Required]
    [StringLength(20)]
    public string Type { get; set; } = "OneToOne"; // OneToOne or Group

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public ICollection<UserConversation> UserConversations { get; set; } = new List<UserConversation>();
}
