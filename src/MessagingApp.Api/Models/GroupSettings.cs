using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MessagingApp.Api.Models;

[Table("GroupSettings")]
public class GroupSettings
{
    [Key]
    public Guid GroupId { get; set; }

    [Required]
    [StringLength(30)]
    public string WhoCanSendMessage { get; set; } = "AllMembers";

    [Required]
    [StringLength(30)]
    public string WhoCanAddMember { get; set; } = "OnlyAdmins";

    [Required]
    [StringLength(30)]
    public string WhoCanEditInfo { get; set; } = "OnlyAdmins";

    public bool RequireApprovalToJoin { get; set; }

    [ForeignKey("GroupId")]
    public Group Group { get; set; } = null!;
}