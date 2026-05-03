using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MessagingApp.Api.Services;
using MessagingApp.Api.DTOs;
using System.Security.Claims;

namespace MessagingApp.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class StickersController : ControllerBase
{
    private readonly IStickerService _stickerService;
    private readonly ILogger<StickersController> _logger;

    public StickersController(IStickerService stickerService, ILogger<StickersController> logger)
    {
        _stickerService = stickerService;
        _logger = logger;
    }

    [HttpGet("packs")]
    public async Task<ActionResult<List<StickerPackDto>>> GetAllStickerPacks()
    {
        try
        {
            var packs = await _stickerService.GetAllStickerPacksAsync();
            var packDtos = packs.Select(p => new StickerPackDto(
                p.Id,
                p.Name,
                p.Description,
                p.IconUrl,
                p.IsDefault,
                p.Stickers.Count,
                p.CreatedAt
            )).ToList();

            return Ok(packDtos);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all sticker packs");
            return StatusCode(500, new { error = "Failed to retrieve sticker packs" });
        }
    }

    [HttpGet("packs/{id}")]
    public async Task<ActionResult<StickerPackDto>> GetStickerPackById(Guid id)
    {
        try
        {
            var pack = await _stickerService.GetStickerPackByIdAsync(id);
            if (pack == null)
            {
                return NotFound(new { error = "Sticker pack not found" });
            }

            var packDto = new StickerPackDto(
                pack.Id,
                pack.Name,
                pack.Description,
                pack.IconUrl,
                pack.IsDefault,
                pack.Stickers.Count,
                pack.CreatedAt
            );

            return Ok(packDto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting sticker pack {PackId}", id);
            return StatusCode(500, new { error = "Failed to retrieve sticker pack" });
        }
    }

    [HttpGet("packs/{packId}/stickers")]
    public async Task<ActionResult<List<StickerDto>>> GetStickersByPackId(Guid packId)
    {
        try
        {
            var stickers = await _stickerService.GetStickersByPackIdAsync(packId);
            var stickerDtos = stickers.Select(s => new StickerDto(
                s.Id,
                s.StickerPackId,
                s.ImageUrl,
                s.Name,
                s.Order
            )).ToList();

            return Ok(stickerDtos);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting stickers for pack {PackId}", packId);
            return StatusCode(500, new { error = "Failed to retrieve stickers" });
        }
    }

    [HttpGet("my-packs")]
    public async Task<ActionResult<List<StickerPackDto>>> GetMyPacks()
    {
        try
        {
            var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var packs = await _stickerService.GetUserStickerPacksAsync(userId);
            
            var packDtos = packs.Select(p => new StickerPackDto(
                p.Id,
                p.Name,
                p.Description,
                p.IconUrl,
                p.IsDefault,
                p.Stickers.Count,
                p.CreatedAt
            )).ToList();

            return Ok(packDtos);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user sticker packs");
            return StatusCode(500, new { error = "Failed to retrieve user sticker packs" });
        }
    }

    [HttpPost("my-packs/add")]
    public async Task<ActionResult> AddStickerPack([FromBody] AddStickerPackRequest request)
    {
        try
        {
            var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var result = await _stickerService.AddStickerPackToUserAsync(userId, request.StickerPackId);

            if (!result)
            {
                return BadRequest(new { error = "Sticker pack already added or doesn't exist" });
            }

            return Ok(new { message = "Sticker pack added successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding sticker pack to user");
            return StatusCode(500, new { error = "Failed to add sticker pack" });
        }
    }

    [HttpDelete("my-packs/{packId}")]
    public async Task<ActionResult> RemoveStickerPack(Guid packId)
    {
        try
        {
            var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var result = await _stickerService.RemoveStickerPackFromUserAsync(userId, packId);

            if (!result)
            {
                return NotFound(new { error = "Sticker pack not found in user's collection" });
            }

            return Ok(new { message = "Sticker pack removed successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing sticker pack from user");
            return StatusCode(500, new { error = "Failed to remove sticker pack" });
        }
    }

    [HttpPut("my-packs/reorder")]
    public async Task<ActionResult> ReorderStickerPacks([FromBody] ReorderStickerPacksRequest request)
    {
        try
        {
            var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var result = await _stickerService.ReorderUserStickerPacksAsync(userId, request.OrderedPackIds);

            if (!result)
            {
                return BadRequest(new { error = "Failed to reorder sticker packs" });
            }

            return Ok(new { message = "Sticker packs reordered successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reordering sticker packs");
            return StatusCode(500, new { error = "Failed to reorder sticker packs" });
        }
    }

    // Admin endpoints for creating sticker packs
    [HttpPost("packs")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<StickerPackDto>> CreateStickerPack([FromBody] CreateStickerPackRequest request)
    {
        try
        {
            var pack = await _stickerService.CreateStickerPackAsync(
                request.Name,
                request.Description,
                request.IconUrl,
                request.IsDefault
            );

            var packDto = new StickerPackDto(
                pack.Id,
                pack.Name,
                pack.Description,
                pack.IconUrl,
                pack.IsDefault,
                0,
                pack.CreatedAt
            );

            return CreatedAtAction(nameof(GetStickerPackById), new { id = pack.Id }, packDto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating sticker pack");
            return StatusCode(500, new { error = "Failed to create sticker pack" });
        }
    }

    [HttpPost("stickers")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<StickerDto>> AddSticker([FromBody] AddStickerRequest request)
    {
        try
        {
            var sticker = await _stickerService.AddStickerToPackAsync(
                request.PackId,
                request.ImageUrl,
                request.Name,
                request.Order
            );

            var stickerDto = new StickerDto(
                sticker.Id,
                sticker.StickerPackId,
                sticker.ImageUrl,
                sticker.Name,
                sticker.Order
            );

            return Ok(stickerDto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding sticker");
            return StatusCode(500, new { error = "Failed to add sticker" });
        }
    }
}
