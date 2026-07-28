using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Net.Http.Headers;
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
    [RequestSizeLimit(11 * 1024 * 1024)] // 10MB file + multipart overhead
    public async Task<ActionResult<MediaUploadResult>> UploadImage(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { Error = "No file uploaded" });
        }

        var userId = GetUserId();
        var result = await _mediaService.UploadImageAsync(
            file,
            userId,
            cancellationToken);

        if (!result.Success)
        {
            return UploadFailure(result);
        }

        return Ok(result);
    }

    [HttpPost("upload-images")]
    [RequestSizeLimit(101 * 1024 * 1024)] // 100MB files + multipart overhead
    public async Task<ActionResult<List<MediaUploadResult>>> UploadImages(
        List<IFormFile> files,
        CancellationToken cancellationToken)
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
            var result = await _mediaService.UploadImageAsync(
                file,
                userId,
                cancellationToken);
            results.Add(result);
        }

        return Ok(results);
    }

    [HttpPost("upload-video")]
    [RequestSizeLimit(101 * 1024 * 1024)] // 100MB file + multipart overhead
    public async Task<ActionResult<MediaUploadResult>> UploadVideo(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { Error = "No file uploaded" });
        }

        var userId = GetUserId();
        var result = await _mediaService.UploadVideoAsync(
            file,
            userId,
            cancellationToken);

        if (!result.Success)
        {
            return UploadFailure(result);
        }

        return Ok(result);
    }

    [HttpPost("upload-audio")]
    [RequestSizeLimit(26 * 1024 * 1024)] // 25MB file + multipart overhead
    public async Task<ActionResult<MediaUploadResult>> UploadAudio(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { Error = "No file uploaded" });
        }

        var userId = GetUserId();
        var result = await _mediaService.UploadAudioAsync(
            file,
            userId,
            cancellationToken);

        if (!result.Success)
        {
            return UploadFailure(result);
        }

        return Ok(result);
    }

    [HttpPost("upload-file")]
    [RequestSizeLimit(101 * 1024 * 1024)] // 100MB file + multipart overhead
    public async Task<ActionResult<MediaUploadResult>> UploadFile(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { Error = "No file uploaded" });
        }

        var userId = GetUserId();
        var result = await _mediaService.UploadFileAsync(
            file,
            userId,
            cancellationToken);

        if (!result.Success)
        {
            return UploadFailure(result);
        }

        return Ok(result);
    }

    [AllowAnonymous]
    [AcceptVerbs("GET", "HEAD")]
    [Route("assets/{assetId:guid}")]
    public Task<IActionResult> GetAsset(
        Guid assetId,
        CancellationToken cancellationToken)
        => StreamAsset(assetId, thumbnail: false, cancellationToken);

    [AllowAnonymous]
    [AcceptVerbs("GET", "HEAD")]
    [Route("assets/{assetId:guid}/thumbnail")]
    public Task<IActionResult> GetThumbnail(
        Guid assetId,
        CancellationToken cancellationToken)
        => StreamAsset(assetId, thumbnail: true, cancellationToken);

    [HttpDelete("assets/{assetId:guid}")]
    public async Task<IActionResult> DeleteAsset(
        Guid assetId,
        CancellationToken cancellationToken)
    {
        var result = await _mediaService.DeleteAssetAsync(
            assetId,
            GetUserId(),
            cancellationToken);

        return result switch
        {
            MediaAssetDeleteResult.Deleted => NoContent(),
            MediaAssetDeleteResult.NotFound => NotFound(),
            MediaAssetDeleteResult.StorageUnavailable => Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Media cleanup is temporarily unavailable",
                detail: "The asset is no longer publicly accessible. Retry deletion later to finish storage cleanup."),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
    }

    [HttpDelete("{*mediaPath}")]
    public async Task<IActionResult> DeleteMedia(string mediaPath)
    {
        var userId = GetUserId();
        var result = await _mediaService.DeleteMediaAsync(mediaPath, userId);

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

    private ActionResult<MediaUploadResult> UploadFailure(
        MediaUploadResult result)
        => result.Retryable
            ? StatusCode(StatusCodes.Status503ServiceUnavailable, result)
            : BadRequest(result);

    private async Task<IActionResult> StreamAsset(
        Guid assetId,
        bool thumbnail,
        CancellationToken cancellationToken)
    {
        var asset = await _mediaService.GetAssetAsync(
            assetId,
            cancellationToken);
        if (asset == null)
        {
            return NotFound();
        }

        var size = thumbnail ? asset.ThumbnailSize : asset.Size;
        var contentType = thumbnail
            ? asset.ThumbnailContentType
            : asset.ContentType;
        if (size == null
            || size < 0
            || string.IsNullOrWhiteSpace(contentType))
        {
            return NotFound();
        }

        if (!TryResolveRange(size.Value, out var offset, out var length))
        {
            Response.StatusCode = StatusCodes.Status416RangeNotSatisfiable;
            Response.Headers.ContentRange = $"bytes */{size.Value}";
            return new EmptyResult();
        }

        var isPartial = offset != 0 || length != size.Value;
        Response.StatusCode = isPartial
            ? StatusCodes.Status206PartialContent
            : StatusCodes.Status200OK;
        Response.ContentType = contentType;
        Response.ContentLength = length;
        Response.Headers.AcceptRanges = "bytes";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        // Chat attachments are capability URLs, so shared caches must not retain
        // them after an owner deletes the backing asset.
        Response.Headers.CacheControl = "private,max-age=300";
        if (isPartial)
        {
            Response.Headers.ContentRange =
                $"bytes {offset}-{offset + length - 1}/{size.Value}";
        }

        if (!thumbnail
            && asset.Kind.Equals("file", StringComparison.OrdinalIgnoreCase))
        {
            var disposition = new ContentDispositionHeaderValue("attachment")
            {
                FileNameStar = asset.OriginalFileName,
            };
            Response.Headers.ContentDisposition = disposition.ToString();
        }

        if (HttpMethods.IsHead(Request.Method) || length == 0)
        {
            return new EmptyResult();
        }

        var copied = await _mediaService.CopyAssetAsync(
            asset,
            thumbnail,
            Response.Body,
            offset,
            length,
            cancellationToken);
        if (copied)
        {
            return new EmptyResult();
        }

        if (!Response.HasStarted)
        {
            Response.Clear();
            return NotFound();
        }

        _logger.LogWarning(
            "Storage object disappeared while streaming media asset {AssetId}",
            assetId);
        return new EmptyResult();
    }

    private bool TryResolveRange(
        long totalLength,
        out long offset,
        out long length)
    {
        offset = 0;
        length = totalLength;
        var rangeHeader = Request.Headers.Range.ToString();
        if (string.IsNullOrWhiteSpace(rangeHeader))
        {
            return true;
        }

        if (totalLength == 0
            || !RangeHeaderValue.TryParse(rangeHeader, out var parsed)
            || !parsed.Unit.Equals("bytes", StringComparison.OrdinalIgnoreCase)
            || parsed.Ranges.Count != 1)
        {
            return false;
        }

        var range = parsed.Ranges.Single();
        long start;
        long end;
        if (range.From.HasValue)
        {
            start = range.From.Value;
            if (start < 0 || start >= totalLength)
            {
                return false;
            }

            end = range.To.HasValue
                ? Math.Min(range.To.Value, totalLength - 1)
                : totalLength - 1;
            if (end < start)
            {
                return false;
            }
        }
        else if (range.To is > 0)
        {
            var suffixLength = Math.Min(range.To.Value, totalLength);
            start = totalLength - suffixLength;
            end = totalLength - 1;
        }
        else
        {
            return false;
        }

        offset = start;
        length = end - start + 1;
        return true;
    }
}
