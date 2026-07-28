using Microsoft.EntityFrameworkCore;
using MessagingApp.Api.Data;
using MessagingApp.Api.Models;

namespace MessagingApp.Api.Migrations;

public static class StickerSeeder
{
    public static async Task SeedDefaultStickersAsync(MessagingDbContext context)
    {
        // Check if stickers already exist
        if (await context.StickerPacks.AnyAsync())
        {
            return; // Already seeded
        }

        // Create default sticker packs
        var emojiPack = new StickerPack
        {
            Id = Guid.NewGuid(),
            Name = "Classic Emojis",
            Description = "Popular emoji expressions",
            IconUrl = "https://em-content.zobj.net/thumbs/120/apple/354/grinning-face_1f600.png",
            IsDefault = true,
            CreatedAt = DateTime.UtcNow
        };

        var animalPack = new StickerPack
        {
            Id = Guid.NewGuid(),
            Name = "Cute Animals",
            Description = "Adorable animal stickers",
            IconUrl = "https://em-content.zobj.net/thumbs/120/apple/354/dog-face_1f436.png",
            IsDefault = true,
            CreatedAt = DateTime.UtcNow
        };

        var handPack = new StickerPack
        {
            Id = Guid.NewGuid(),
            Name = "Hand Gestures",
            Description = "Express yourself with hands",
            IconUrl = "https://em-content.zobj.net/thumbs/120/apple/354/thumbs-up_1f44d.png",
            // Optional catalog pack: existing installations are preserved by
            // the MakeHandGesturesOptional migration, while new users can add
            // it from the sticker picker.
            IsDefault = false,
            CreatedAt = DateTime.UtcNow
        };

        context.StickerPacks.AddRange(emojiPack, animalPack, handPack);

        // Add stickers to Classic Emojis pack
        var emojiStickers = new List<Sticker>
        {
            new() { Id = Guid.NewGuid(), StickerPackId = emojiPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/grinning-face_1f600.png", Name = "Grinning", Order = 0, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = emojiPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/face-with-tears-of-joy_1f602.png", Name = "Joy", Order = 1, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = emojiPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/smiling-face-with-heart-eyes_1f60d.png", Name = "Heart Eyes", Order = 2, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = emojiPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/fire_1f525.png", Name = "Fire", Order = 3, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = emojiPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/red-heart_2764-fe0f.png", Name = "Red Heart", Order = 4, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = emojiPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/partying-face_1f973.png", Name = "Party", Order = 5, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = emojiPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/face-blowing-a-kiss_1f618.png", Name = "Kiss", Order = 6, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = emojiPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/thinking-face_1f914.png", Name = "Thinking", Order = 7, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = emojiPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/face-screaming-in-fear_1f631.png", Name = "Screaming", Order = 8, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = emojiPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/winking-face_1f609.png", Name = "Wink", Order = 9, CreatedAt = DateTime.UtcNow },
        };

        // Add stickers to Cute Animals pack
        var animalStickers = new List<Sticker>
        {
            new() { Id = Guid.NewGuid(), StickerPackId = animalPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/dog-face_1f436.png", Name = "Dog", Order = 0, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = animalPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/cat-face_1f431.png", Name = "Cat", Order = 1, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = animalPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/panda_1f43c.png", Name = "Panda", Order = 2, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = animalPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/bear_1f43b.png", Name = "Bear", Order = 3, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = animalPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/rabbit-face_1f430.png", Name = "Rabbit", Order = 4, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = animalPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/fox_1f98a.png", Name = "Fox", Order = 5, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = animalPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/koala_1f428.png", Name = "Koala", Order = 6, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = animalPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/tiger-face_1f42f.png", Name = "Tiger", Order = 7, CreatedAt = DateTime.UtcNow },
        };

        // Add stickers to Hand Gestures pack
        var handStickers = new List<Sticker>
        {
            new() { Id = Guid.NewGuid(), StickerPackId = handPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/thumbs-up_1f44d.png", Name = "Thumbs Up", Order = 0, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = handPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/thumbs-down_1f44e.png", Name = "Thumbs Down", Order = 1, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = handPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/clapping-hands_1f44f.png", Name = "Clap", Order = 2, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = handPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/waving-hand_1f44b.png", Name = "Wave", Order = 3, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = handPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/folded-hands_1f64f.png", Name = "Pray", Order = 4, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = handPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/victory-hand_270c-fe0f.png", Name = "Peace", Order = 5, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = handPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/ok-hand_1f44c.png", Name = "OK", Order = 6, CreatedAt = DateTime.UtcNow },
            new() { Id = Guid.NewGuid(), StickerPackId = handPack.Id, ImageUrl = "https://em-content.zobj.net/source/apple/354/flexed-biceps_1f4aa.png", Name = "Strong", Order = 7, CreatedAt = DateTime.UtcNow },
        };

        context.Stickers.AddRange(emojiStickers);
        context.Stickers.AddRange(animalStickers);
        context.Stickers.AddRange(handStickers);

        await context.SaveChangesAsync();
    }
}
