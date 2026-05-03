namespace MessagingApp.Api.Models;

public class StickerPack
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public required string IconUrl { get; set; }
    public bool IsDefault { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<Sticker> Stickers { get; set; } = new();
    public List<UserStickerPack> UserStickerPacks { get; set; } = new();
}
