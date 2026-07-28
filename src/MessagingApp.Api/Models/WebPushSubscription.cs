using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MessagingApp.Api.Models;

[Table("WebPushSubscriptions")]
public class WebPushSubscription
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public Guid Id { get; set; }

    [Required]
    public Guid UserId { get; set; }

    [Required]
    [StringLength(2048)]
    public string Endpoint { get; set; } = string.Empty;

    [Required]
    [StringLength(64)]
    public string EndpointHash { get; set; } = string.Empty;

    [Required]
    [StringLength(255)]
    public string P256dh { get; set; } = string.Empty;

    [Required]
    [StringLength(255)]
    public string Auth { get; set; } = string.Empty;

    [StringLength(200)]
    public string? DeviceName { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime LastUsedAt { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(UserId))]
    public User User { get; set; } = null!;
}
