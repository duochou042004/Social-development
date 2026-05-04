using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MessagingApp.Api.Models;

[Table("UserGroups")]
public class UserGroup
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public Guid Id { get; set; }

    [Required]
    public Guid UserId { get; set; }

    [Required]
    public Guid GroupId { get; set; }

    [Required]
    [StringLength(20)]
    public string Role { get; set; } = "Member";

    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
    public DateTime? MutedUntil { get; set; }

    /// <summary>
    /// Notification level for this group: "All" | "MentionOnly" | "None"
    /// </summary>
    [Required]
    [StringLength(20)]
    public string NotificationLevel { get; set; } = "All";

    public bool IsBanned { get; set; }

    /// <summary>
    /// Pending approval flag. False means the user requested to join (via invite when
    /// RequireApprovalToJoin is enabled) but admins have not approved yet. Pending
    /// members do not participate in the conversation until approved.
    /// </summary>
    public bool IsApproved { get; set; } = true;

    public int UnreadCount { get; set; }
    public DateTime? LastReadAt { get; set; }

    [ForeignKey("UserId")]
    public User User { get; set; } = null!;

    [ForeignKey("GroupId")]
    public Group Group { get; set; } = null!;
}