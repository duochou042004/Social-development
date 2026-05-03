using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using MessagingApp.Api.Services;
using MessagingApp.Api.DTOs;

namespace MessagingApp.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class MediaController : ControllerBase
{
    private readonly IMediaService _mediaService;
    private readonly ILogger<MediaController> _logger;

    public MediaController(IMediaService mediaService, ILogger<MediaController> logger)
    {
        _mediaService = mediaService;
        _logger = logger;
    }

    [HttpPost("upload-image")]
    [RequestSizeLimit(10 * 1024 * 1024)] // 10MB
    public async Task<ActionResult<MediaUploadResult>> UploadImage(IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { Error = "No file uploaded" });
        }

        var userId = GetUserId();
        var result = await _mediaService.UploadImageAsync(file, userId);

        if (!result.Success)
        {
            return BadRequest(result);
        }

        return Ok(result);
    }

    [HttpPost("upload-images")]
    [RequestSizeLimit(100 * 1024 * 1024)] // 100MB for multiple images
    public async Task<ActionResult<List<MediaUploadResult>>> UploadImages(List<IFormFile> files)
    {
        if (files == null || files.Count == 0)
        {
            return BadRequest(new { Error = "No files uploaded" });
        }

        if (files.Count > 10)
        {
            return BadRequest(new { Error = "Maximum 10 images allowed" });
        }

        var userId = GetUserId();
        var results = new List<MediaUploadResult>();

        foreach (var file in files)
        {
            var result = await _mediaService.UploadImageAsync(file, userId);
            results.Add(result);
        }

        return Ok(results);
    }

    [HttpPost("upload-video")]
    [RequestSizeLimit(100 * 1024 * 1024)] // 100MB
    public async Task<ActionResult<MediaUploadResult>> UploadVideo(IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { Error = "No file uploaded" });
        }

        var userId = GetUserId();
        var result = await _mediaService.UploadVideoAsync(file, userId);

        if (!result.Success)
        {
            return BadRequest(result);
        }

        return Ok(result);
    }

    [HttpPost("upload-audio")]
    [RequestSizeLimit(25 * 1024 * 1024)] // 25MB
    public async Task<ActionResult<MediaUploadResult>> UploadAudio(IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { Error = "No file uploaded" });
        }

        var userId = GetUserId();
        var result = await _mediaService.UploadAudioAsync(file, userId);

        if (!result.Success)
        {
            return BadRequest(result);
        }

        return Ok(result);
    }

    [HttpPost("upload-file")]
    [RequestSizeLimit(100 * 1024 * 1024)] // 100MB
    public async Task<ActionResult<MediaUploadResult>> UploadFile(IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { Error = "No file uploaded" });
        }

        var userId = GetUserId();
        var result = await _mediaService.UploadFileAsync(file, userId);

        if (!result.Success)
        {
            return BadRequest(result);
        }

        return Ok(result);
    }

    [HttpDelete("{*mediaPath}")]
    public async Task<IActionResult> DeleteMedia(string mediaPath)
    {
        // Only allow users to delete their own media
        var userId = GetUserId();
        
        // Check if the media path contains the user's ID
        if (!mediaPath.Contains(userId.ToString()))
        {
            return Forbid();
        }

        var fullUrl = $"http://localhost:5071/media/{mediaPath}";
        var result = await _mediaService.DeleteMediaAsync(fullUrl);

        if (!result)
        {
            return NotFound();
        }

        return NoContent();
    }

    private Guid GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        return Guid.Parse(userIdClaim!.Value);
    }
}
