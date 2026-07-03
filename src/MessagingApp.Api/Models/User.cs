using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MessagingApp.Api.Models;

[Table("Users")]
public class User
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public Guid Id { get; set; }

    // Email is the authentication identifier (OTP is delivered here via Brevo).
    // Nullable so pre-existing phone-registered rows migrate without a backfill;
    // required at the DTO layer for all new registrations.
    [EmailAddress]
    [StringLength(256)]
    public string? Email { get; set; }

    // Retained as optional profile data. No longer the auth identifier, so new
    // email-registered users leave it empty.
    [StringLength(20)]
    public string PhoneNumber { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string DisplayName { get; set; } = string.Empty;

    [StringLength(500)]
    public string? AvatarUrl { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? LastSeenAt { get; set; }

    // Privacy settings
    public bool ShowReadReceipts { get; set; } = true;
    public bool ShowLastSeen { get; set; } = true;

    // Navigation properties
    public ICollection<UserConversation> UserConversations { get; set; } = new List<UserConversation>();
}
