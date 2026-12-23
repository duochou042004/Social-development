using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MessagingApp.Api.Models;

[Table("RefreshTokens")]
public class RefreshToken
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public Guid Id { get; set; }

    [Required]
    public Guid UserId { get; set; }

    // SHA-256 digest (upper-case hex); the token itself is only in the client's cookie.
    [Required]
    [StringLength(500)]
    public string Token { get; set; } = string.Empty;

    public DateTime ExpiresAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public bool IsRevoked { get; set; } = false;

    // Set when a refresh replaced this token; null when it was revoked for another reason.
    public DateTime? RotatedAt { get; set; }

    // All tokens that descend from one login share this ID.
    public Guid FamilyId { get; set; } = Guid.NewGuid();

    // Navigation property
    [ForeignKey("UserId")]
    public User User { get; set; } = null!;
}
