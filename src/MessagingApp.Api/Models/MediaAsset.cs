using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MessagingApp.Api.Models;

[Table("MediaAssets")]
public sealed class MediaAsset
{
    [Key]
    public Guid Id { get; set; }

    [Required]
    public Guid OwnerId { get; set; }

    [Required]
    [StringLength(20)]
    public string Kind { get; set; } = string.Empty;

    [Required]
    [StringLength(512)]
    public string StorageKey { get; set; } = string.Empty;

    [StringLength(512)]
    public string? ThumbnailStorageKey { get; set; }

    [Required]
    [StringLength(255)]
    public string OriginalFileName { get; set; } = string.Empty;

    [Required]
    [StringLength(255)]
    public string ContentType { get; set; } = "application/octet-stream";

    [StringLength(255)]
    public string? ThumbnailContentType { get; set; }

    public long Size { get; set; }
    public long? ThumbnailSize { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? DeletedAt { get; set; }

    [ForeignKey(nameof(OwnerId))]
    public User Owner { get; set; } = null!;
}
