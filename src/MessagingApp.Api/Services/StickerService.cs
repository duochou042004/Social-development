using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace MessagingApp.Api.Services;

public class StickerService : IStickerService
{
    private readonly MessagingDbContext _context;
    private readonly ILogger<StickerService> _logger;

    public StickerService(MessagingDbContext context, ILogger<StickerService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<List<StickerPack>> GetAllStickerPacksAsync()
    {
        return await _context.StickerPacks
            .Include(sp => sp.Stickers)
            .OrderBy(sp => sp.CreatedAt)
            .ToListAsync();
    }

    public async Task<StickerPack?> GetStickerPackByIdAsync(Guid id)
    {
        return await _context.StickerPacks
            .Include(sp => sp.Stickers)
            .FirstOrDefaultAsync(sp => sp.Id == id);
    }

    public async Task<List<Sticker>> GetStickersByPackIdAsync(Guid packId)
    {
        return await _context.Stickers
            .Where(s => s.StickerPackId == packId)
            .OrderBy(s => s.Order)
            .ToListAsync();
    }

    public async Task<List<StickerPack>> GetUserStickerPacksAsync(Guid userId)
    {
        // Get user's custom packs
        var userPacks = await _context.UserStickerPacks
            .Include(usp => usp.StickerPack)
            .ThenInclude(sp => sp!.Stickers)
            .Where(usp => usp.UserId == userId)
            .OrderBy(usp => usp.Order)
            .Select(usp => usp.StickerPack!)
            .ToListAsync();

        // Get default packs
        var defaultPacks = await _context.StickerPacks
            .Include(sp => sp.Stickers)
            .Where(sp => sp.IsDefault)
            .OrderBy(sp => sp.CreatedAt)
            .ToListAsync();

        // Combine and remove duplicates
        var allPacks = defaultPacks.Concat(userPacks)
            .GroupBy(sp => sp.Id)
            .Select(g => g.First())
            .ToList();

        return allPacks;
    }

    public async Task<bool> AddStickerPackToUserAsync(Guid userId, Guid stickerPackId)
    {
        try
        {
            // Default packs are already available to every user. Only optional
            // catalog packs need a membership row.
            var pack = await _context.StickerPacks
                .AsNoTracking()
                .FirstOrDefaultAsync(sp => sp.Id == stickerPackId);
            if (pack == null || pack.IsDefault)
            {
                return false;
            }

            var exists = await _context.UserStickerPacks
                .AnyAsync(usp => usp.UserId == userId && usp.StickerPackId == stickerPackId);

            if (exists)
            {
                return false;
            }

            // Get next order number
            var maxOrder = await _context.UserStickerPacks
                .Where(usp => usp.UserId == userId)
                .MaxAsync(usp => (int?)usp.Order) ?? -1;

            var userStickerPack = new UserStickerPack
            {
                UserId = userId,
                StickerPackId = stickerPackId,
                Order = maxOrder + 1,
                AddedAt = DateTime.UtcNow
            };

            _context.UserStickerPacks.Add(userStickerPack);
            await _context.SaveChangesAsync();

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding sticker pack {PackId} to user {UserId}", stickerPackId, userId);
            return false;
        }
    }

    public async Task<bool> RemoveStickerPackFromUserAsync(Guid userId, Guid stickerPackId)
    {
        try
        {
            var isDefault = await _context.StickerPacks
                .Where(sp => sp.Id == stickerPackId)
                .Select(sp => sp.IsDefault)
                .FirstOrDefaultAsync();
            if (isDefault)
            {
                return false;
            }

            var userStickerPack = await _context.UserStickerPacks
                .FirstOrDefaultAsync(usp => usp.UserId == userId && usp.StickerPackId == stickerPackId);

            if (userStickerPack == null)
            {
                return false;
            }

            _context.UserStickerPacks.Remove(userStickerPack);
            await _context.SaveChangesAsync();

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing sticker pack {PackId} from user {UserId}", stickerPackId, userId);
            return false;
        }
    }

    public async Task<bool> ReorderUserStickerPacksAsync(Guid userId, List<Guid> orderedPackIds)
    {
        try
        {
            var userPacks = await _context.UserStickerPacks
                .Where(usp => usp.UserId == userId)
                .ToListAsync();

            for (int i = 0; i < orderedPackIds.Count; i++)
            {
                var pack = userPacks.FirstOrDefault(usp => usp.StickerPackId == orderedPackIds[i]);
                if (pack != null)
                {
                    pack.Order = i;
                }
            }

            await _context.SaveChangesAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reordering sticker packs for user {UserId}", userId);
            return false;
        }
    }

    public async Task<StickerPack> CreateStickerPackAsync(string name, string? description, string iconUrl, bool isDefault)
    {
        var stickerPack = new StickerPack
        {
            Id = Guid.NewGuid(),
            Name = name,
            Description = description,
            IconUrl = iconUrl,
            IsDefault = isDefault,
            CreatedAt = DateTime.UtcNow
        };

        _context.StickerPacks.Add(stickerPack);
        await _context.SaveChangesAsync();

        return stickerPack;
    }

    public async Task<Sticker> AddStickerToPackAsync(Guid packId, string imageUrl, string? name, int order)
    {
        var sticker = new Sticker
        {
            Id = Guid.NewGuid(),
            StickerPackId = packId,
            ImageUrl = imageUrl,
            Name = name,
            Order = order,
            CreatedAt = DateTime.UtcNow
        };

        _context.Stickers.Add(sticker);
        await _context.SaveChangesAsync();

        return sticker;
    }
}
