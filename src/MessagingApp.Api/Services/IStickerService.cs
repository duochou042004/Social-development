using MessagingApp.Api.Models;

namespace MessagingApp.Api.Services;

public interface IStickerService
{
    Task<List<StickerPack>> GetAllStickerPacksAsync();
    Task<StickerPack?> GetStickerPackByIdAsync(Guid id);
    Task<List<Sticker>> GetStickersByPackIdAsync(Guid packId);
    Task<List<StickerPack>> GetUserStickerPacksAsync(Guid userId);
    Task<bool> AddStickerPackToUserAsync(Guid userId, Guid stickerPackId);
    Task<bool> RemoveStickerPackFromUserAsync(Guid userId, Guid stickerPackId);
    Task<bool> ReorderUserStickerPacksAsync(Guid userId, List<Guid> orderedPackIds);
    Task<StickerPack> CreateStickerPackAsync(string name, string? description, string iconUrl, bool isDefault);
    Task<Sticker> AddStickerToPackAsync(Guid packId, string imageUrl, string? name, int order);
}
