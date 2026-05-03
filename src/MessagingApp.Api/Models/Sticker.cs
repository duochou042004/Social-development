namespace MessagingApp.Api.Models;

public class Sticker
{
    public Guid Id { get; set; }
    public Guid StickerPackId { get; set; }
    public required string ImageUrl { get; set; }
    public string? Name { get; set; }
    public int Order { get; set; }
    public DateTime CreatedAt { get; set; }
    
    public StickerPack? StickerPack { get; set; }
}
