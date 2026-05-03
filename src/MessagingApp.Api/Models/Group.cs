using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MessagingApp.Api.Models;

[Table("Groups")]
public class Group
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public Guid Id { get; set; }

    [Required]
    public Guid ConversationId { get; set; }

    [Required]
    [StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; set; }

    [StringLength(500)]
    public string? AvatarUrl { get; set; }

    [Required]
    public Guid OwnerId { get; set; }

    [Required]
    [StringLength(20)]
    public string Type { get; set; } = "Group";

    public bool IsPublic { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    [ForeignKey("ConversationId")]
    public Conversation Conversation { get; set; } = null!;

    [ForeignKey("OwnerId")]
    public User Owner { get; set; } = null!;

    public ICollection<UserGroup> UserGroups { get; set; } = new List<UserGroup>();
    public GroupSettings? Settings { get; set; }
    public Channel? Channel { get; set; }
    public ICollection<GroupInviteLink> InviteLinks { get; set; } = new List<GroupInviteLink>();
    public ICollection<PinnedMessage> PinnedMessages { get; set; } = new List<PinnedMessage>();
}