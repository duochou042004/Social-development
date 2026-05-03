namespace MessagingApp.Api.Models;

public class UserStickerPack
{
    public Guid UserId { get; set; }
    public Guid StickerPackId { get; set; }
    public int Order { get; set; }
    public DateTime AddedAt { get; set; }
    
    public User? User { get; set; }
    public StickerPack? StickerPack { get; set; }
}
