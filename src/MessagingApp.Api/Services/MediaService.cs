using MessagingApp.Api.Configuration;
using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using Microsoft.EntityFrameworkCore;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Bmp;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace MessagingApp.Api.Services;

public sealed class MediaService : IMediaService
{
    private const long MaxImageSize = 10 * 1024 * 1024;
    private const long MaxVideoSize = 100 * 1024 * 1024;
    private const long MaxAudioSize = 25 * 1024 * 1024;
    private const long MaxFileSize = 100 * 1024 * 1024;
    private const long MaxImagePixels = 40_000_000;
    private const int MaxImageDimension = 12_000;

    private static readonly HashSet<string> ImageExtensions = new(
        [".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp"],
        StringComparer.OrdinalIgnoreCase);

    // Only the decoders for the allowed image extensions are registered, so content of
    // any other format (for example TIFF) is rejected before a decoder runs (F-01).
    private static readonly SixLabors.ImageSharp.Configuration ImageDecoderConfiguration = new(
        new JpegConfigurationModule(),
        new PngConfigurationModule(),
        new GifConfigurationModule(),
        new WebpConfigurationModule(),
        new BmpConfigurationModule());

    private static readonly IReadOnlyDictionary<string, IImageFormat> ImageFormatsByExtension =
        new Dictionary<string, IImageFormat>(StringComparer.OrdinalIgnoreCase)
        {
            [".jpg"] = JpegFormat.Instance,
            [".jpeg"] = JpegFormat.Instance,
            [".png"] = PngFormat.Instance,
            [".gif"] = GifFormat.Instance,
            [".webp"] = WebpFormat.Instance,
            [".bmp"] = BmpFormat.Instance,
        };

    private static readonly HashSet<string> VideoExtensions = new(
        [".mp4", ".mov", ".avi", ".mkv", ".webm"],
        StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> AudioExtensions = new(
        [".mp3", ".m4a", ".ogg", ".wav", ".aac", ".webm"],
        StringComparer.OrdinalIgnoreCase);

    private static readonly IReadOnlyDictionary<string, string> VideoContentTypes =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".mp4"] = "video/mp4",
            [".mov"] = "video/quicktime",
            [".avi"] = "video/x-msvideo",
            [".mkv"] = "video/x-matroska",
            [".webm"] = "video/webm",
        };

    private static readonly IReadOnlyDictionary<string, string> AudioContentTypes =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".mp3"] = "audio/mpeg",
            [".m4a"] = "audio/mp4",
            [".ogg"] = "audio/ogg",
            [".wav"] = "audio/wav",
            [".aac"] = "audio/aac",
            [".webm"] = "audio/webm",
        };

    private static readonly IReadOnlyDictionary<string, string> DocumentContentTypes =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = "application/pdf",
            [".doc"] = "application/msword",
            [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            [".xls"] = "application/vnd.ms-excel",
            [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            [".ppt"] = "application/vnd.ms-powerpoint",
            [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            [".txt"] = "text/plain",
            [".zip"] = "application/zip",
            [".rar"] = "application/vnd.rar",
        };

    private readonly ILogger<MediaService> _logger;
    private readonly IMediaObjectStorage _storage;
    private readonly IMalwareScanner _malwareScanner;
    private readonly MessagingDbContext _dbContext;
    private readonly LegacyMediaFileStore _legacyMedia;
    private readonly MediaDurationProbe _durationProbe;
    private readonly string _baseUrl;

    public MediaService(
        IWebHostEnvironment environment,
        ILogger<MediaService> logger,
        IConfiguration configuration,
        IMediaObjectStorage storage,
        IMalwareScanner malwareScanner,
        MessagingDbContext dbContext)
    {
        _logger = logger;
        _storage = storage;
        _malwareScanner = malwareScanner;
        _dbContext = dbContext;
        _legacyMedia = new LegacyMediaFileStore(environment, logger);
        _durationProbe = new MediaDurationProbe(logger);
        _baseUrl = (configuration[
                $"{DeploymentSettings.SectionName}:PublicBaseUrl"]
            ?? DeploymentSettings.DefaultPublicBaseUrl).TrimEnd('/');
    }

    public async Task<MediaUploadResult> UploadImageAsync(
        IFormFile file,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(file.FileName);
        var validationError = ValidateUpload(
            file,
            extension,
            ImageExtensions,
            MaxImageSize,
            "Invalid image format",
            "Image too large (max 10MB)");
        if (validationError != null)
        {
            return validationError;
        }

        try
        {
            await using (var scanStream = file.OpenReadStream())
            {
                var scanFailure = await ScanForMalwareAsync(
                    scanStream,
                    userId,
                    kind: "image",
                    cancellationToken);
                if (scanFailure != null)
                {
                    return scanFailure;
                }
            }

            int width;
            int height;
            string contentType;
            await using var inspectionStream = file.OpenReadStream();
            var imageInfo = await Image.IdentifyAsync(
                new DecoderOptions
                {
                    Configuration = ImageDecoderConfiguration,
                    MaxFrames = 1,
                    SkipMetadata = true,
                },
                inspectionStream,
                cancellationToken);
            if (!ImageFormatsByExtension.TryGetValue(extension, out var expectedFormat)
                || imageInfo.Metadata.DecodedImageFormat != expectedFormat)
            {
                return UnsupportedImageContent();
            }

            width = imageInfo.Width;
            height = imageInfo.Height;
            if (width > MaxImageDimension
                || height > MaxImageDimension
                || (long)width * height > MaxImagePixels)
            {
                return Failed(
                    "Image dimensions are too large (max 40 megapixels and 12000 pixels per side)");
            }

            contentType = imageInfo.Metadata.DecodedImageFormat?.DefaultMimeType
                ?? "application/octet-stream";
            inspectionStream.Position = 0;
            using var image = await Image.LoadAsync(
                new DecoderOptions
                {
                    Configuration = ImageDecoderConfiguration,
                    MaxFrames = 1,
                    SkipMetadata = true,
                    TargetSize = new Size(300, 300),
                },
                inspectionStream,
                cancellationToken);

            image.Mutate(context => context.Resize(new ResizeOptions
            {
                Mode = ResizeMode.Max,
                Size = new Size(300, 300),
            }));
            await using var thumbnail = new MemoryStream();
            await image.SaveAsync(
                thumbnail,
                new JpegEncoder { Quality = 80 },
                cancellationToken);
            thumbnail.Position = 0;

            await using var original = file.OpenReadStream();
            var result = await StoreAssetAsync(
                file,
                userId,
                kind: "image",
                extension,
                contentType,
                original,
                thumbnail,
                cancellationToken);
            result.Width = width;
            result.Height = height;
            return result;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (UnknownImageFormatException)
        {
            return UnsupportedImageContent();
        }
        catch (InvalidImageContentException)
        {
            return new MediaUploadResult
            {
                Success = false,
                Error = "Image content is invalid",
            };
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Error uploading image");
            return Failed("Failed to upload image", retryable: true);
        }
    }

    public async Task<MediaUploadResult> UploadVideoAsync(
        IFormFile file,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(file.FileName);
        var validationError = ValidateUpload(
            file,
            extension,
            VideoExtensions,
            MaxVideoSize,
            "Invalid video format",
            "Video too large (max 100MB)");
        if (validationError != null)
        {
            return validationError;
        }

        var temporaryPath = GetTemporaryMediaPath(extension);
        try
        {
            await CopyFormFileToPathAsync(file, temporaryPath, cancellationToken);
            await using (var inspection = OpenTemporaryMedia(temporaryPath))
            {
                if (!await MediaContentInspector.MatchesExtensionAsync(
                        inspection,
                        extension,
                        cancellationToken))
                {
                    return Failed(
                        "Video content does not match the selected file type");
                }
            }

            await using (var scanStream = OpenTemporaryMedia(temporaryPath))
            {
                var scanFailure = await ScanForMalwareAsync(
                    scanStream,
                    userId,
                    kind: "video",
                    cancellationToken);
                if (scanFailure != null)
                {
                    return scanFailure;
                }
            }

            var duration = await _durationProbe.ReadAsync(
                temporaryPath,
                cancellationToken);
            await using var content = OpenTemporaryMedia(temporaryPath);
            var result = await StoreAssetAsync(
                file,
                userId,
                kind: "video",
                extension,
                VideoContentTypes[extension],
                content,
                thumbnail: null,
                cancellationToken);
            result.Duration = duration;
            result.ThumbnailUrl =
                $"{_baseUrl}/media/thumbnails/video_placeholder.svg";
            return result;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Error uploading video");
            return Failed("Failed to upload video", retryable: true);
        }
        finally
        {
            DeleteTemporaryFile(temporaryPath);
        }
    }

    public async Task<MediaUploadResult> UploadAudioAsync(
        IFormFile file,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(file.FileName);
        var validationError = ValidateUpload(
            file,
            extension,
            AudioExtensions,
            MaxAudioSize,
            "Invalid audio format",
            "Audio too large (max 25MB)");
        if (validationError != null)
        {
            return validationError;
        }

        var temporaryPath = GetTemporaryMediaPath(extension);
        try
        {
            await CopyFormFileToPathAsync(file, temporaryPath, cancellationToken);
            await using (var inspection = OpenTemporaryMedia(temporaryPath))
            {
                if (!await MediaContentInspector.MatchesExtensionAsync(
                        inspection,
                        extension,
                        cancellationToken))
                {
                    return Failed(
                        "Audio content does not match the selected file type");
                }
            }

            await using (var scanStream = OpenTemporaryMedia(temporaryPath))
            {
                var scanFailure = await ScanForMalwareAsync(
                    scanStream,
                    userId,
                    kind: "audio",
                    cancellationToken);
                if (scanFailure != null)
                {
                    return scanFailure;
                }
            }

            var duration = await _durationProbe.ReadAsync(
                temporaryPath,
                cancellationToken);
            await using var content = OpenTemporaryMedia(temporaryPath);
            var result = await StoreAssetAsync(
                file,
                userId,
                kind: "audio",
                extension,
                AudioContentTypes[extension],
                content,
                thumbnail: null,
                cancellationToken);
            result.Duration = duration;
            return result;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Error uploading audio");
            return Failed("Failed to upload audio", retryable: true);
        }
        finally
        {
            DeleteTemporaryFile(temporaryPath);
        }
    }

    public async Task<MediaUploadResult> UploadFileAsync(
        IFormFile file,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(file.FileName);
        var allowedExtensions = DocumentContentTypes.Keys.ToHashSet(
            StringComparer.OrdinalIgnoreCase);
        var validationError = ValidateUpload(
            file,
            extension,
            allowedExtensions,
            MaxFileSize,
            "File type not allowed",
            "File too large (max 100MB)");
        if (validationError != null)
        {
            return validationError;
        }

        try
        {
            await using (var inspection = file.OpenReadStream())
            {
                if (!await MediaContentInspector.MatchesExtensionAsync(
                        inspection,
                        extension,
                        cancellationToken))
                {
                    return Failed(
                        "File content does not match the selected file type");
                }
            }

            await using (var scanStream = file.OpenReadStream())
            {
                var scanFailure = await ScanForMalwareAsync(
                    scanStream,
                    userId,
                    kind: "file",
                    cancellationToken);
                if (scanFailure != null)
                {
                    return scanFailure;
                }
            }

            await using var content = file.OpenReadStream();
            return await StoreAssetAsync(
                file,
                userId,
                kind: "file",
                extension,
                DocumentContentTypes[extension],
                content,
                thumbnail: null,
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Error uploading file");
            return Failed("Failed to upload file", retryable: true);
        }
    }

    public Task<MediaAsset?> GetAssetAsync(
        Guid assetId,
        CancellationToken cancellationToken = default)
        => _dbContext.MediaAssets
            .AsNoTracking()
            .SingleOrDefaultAsync(
                asset => asset.Id == assetId && asset.DeletedAt == null,
                cancellationToken);

    public Task<bool> CopyAssetAsync(
        MediaAsset asset,
        bool thumbnail,
        Stream destination,
        long offset,
        long length,
        CancellationToken cancellationToken = default)
    {
        var key = thumbnail ? asset.ThumbnailStorageKey : asset.StorageKey;
        if (string.IsNullOrWhiteSpace(key))
        {
            return Task.FromResult(false);
        }

        return _storage.CopyToAsync(
            key,
            destination,
            offset,
            length,
            cancellationToken);
    }

    public async Task<MediaAssetDeleteResult> DeleteAssetAsync(
        Guid assetId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var asset = await _dbContext.MediaAssets.SingleOrDefaultAsync(
            candidate => candidate.Id == assetId && candidate.OwnerId == userId,
            cancellationToken);
        if (asset == null)
        {
            return MediaAssetDeleteResult.NotFound;
        }

        if (asset.DeletedAt == null)
        {
            asset.DeletedAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        try
        {
            await _storage.DeleteAsync(asset.StorageKey, cancellationToken);
            if (!string.IsNullOrWhiteSpace(asset.ThumbnailStorageKey))
            {
                await _storage.DeleteAsync(
                    asset.ThumbnailStorageKey,
                    cancellationToken);
            }

            _dbContext.MediaAssets.Remove(asset);
            await _dbContext.SaveChangesAsync(cancellationToken);
            _logger.LogInformation(
                "Media asset {AssetId} deleted by owner {OwnerId}",
                assetId,
                userId);
            return MediaAssetDeleteResult.Deleted;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Media asset {AssetId} was hidden but object cleanup failed; deletion can be retried",
                assetId);
            return MediaAssetDeleteResult.StorageUnavailable;
        }
    }

    public Task<bool> DeleteMediaAsync(string mediaPath, Guid userId)
        => _legacyMedia.DeleteAsync(mediaPath, userId);

    public string GetMediaPath(string relativePath)
        => _legacyMedia.GetPath(relativePath);

    private async Task<MediaUploadResult> StoreAssetAsync(
        IFormFile file,
        Guid userId,
        string kind,
        string extension,
        string contentType,
        Stream content,
        MemoryStream? thumbnail,
        CancellationToken cancellationToken)
    {
        var assetId = Guid.NewGuid();
        var normalizedExtension = extension.ToLowerInvariant();
        var objectPrefix = $"assets/{userId:D}/{assetId:D}";
        var storageKey = $"{objectPrefix}/original{normalizedExtension}";
        var thumbnailKey = thumbnail == null
            ? null
            : $"{objectPrefix}/thumbnail.jpg";
        var originalStored = false;
        var thumbnailStored = false;
        MediaAsset? asset = null;

        try
        {
            await _storage.StoreAsync(
                storageKey,
                content,
                file.Length,
                contentType,
                cancellationToken);
            originalStored = true;

            if (thumbnail != null && thumbnailKey != null)
            {
                await _storage.StoreAsync(
                    thumbnailKey,
                    thumbnail,
                    thumbnail.Length,
                    "image/jpeg",
                    cancellationToken);
                thumbnailStored = true;
            }

            asset = new MediaAsset
            {
                Id = assetId,
                OwnerId = userId,
                Kind = kind,
                StorageKey = storageKey,
                ThumbnailStorageKey = thumbnailKey,
                OriginalFileName = NormalizeOriginalFileName(file.FileName),
                ContentType = contentType,
                ThumbnailContentType = thumbnail == null ? null : "image/jpeg",
                Size = file.Length,
                ThumbnailSize = thumbnail?.Length,
                CreatedAt = DateTime.UtcNow,
            };
            _dbContext.MediaAssets.Add(asset);
            await _dbContext.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Media asset {AssetId} ({Kind}) uploaded by user {UserId}",
                assetId,
                kind,
                userId);

            return new MediaUploadResult
            {
                Success = true,
                MediaUrl = GetAssetUrl(assetId),
                ThumbnailUrl = thumbnail == null
                    ? null
                    : GetAssetUrl(assetId, thumbnail: true),
                FileName = asset.OriginalFileName,
                Size = asset.Size,
                MimeType = asset.ContentType,
            };
        }
        catch
        {
            if (asset != null)
            {
                _dbContext.Entry(asset).State = EntityState.Detached;
            }

            if (thumbnailStored && thumbnailKey != null)
            {
                await TryDeleteStoredObjectAsync(thumbnailKey);
            }

            if (originalStored)
            {
                await TryDeleteStoredObjectAsync(storageKey);
            }

            throw;
        }
    }

    private async Task TryDeleteStoredObjectAsync(string key)
    {
        try
        {
            await _storage.DeleteAsync(key);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Failed to roll back media object {StorageKey}",
                key);
        }
    }

    private async Task<MediaUploadResult?> ScanForMalwareAsync(
        Stream content,
        Guid userId,
        string kind,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _malwareScanner.ScanAsync(
                content,
                cancellationToken);
            if (result.IsClean)
            {
                return null;
            }

            _logger.LogWarning(
                "Malware scanner rejected {Kind} upload from user {UserId} with signature {ThreatName}",
                kind,
                userId,
                result.ThreatName);
            return Failed("Upload rejected by security scan");
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Malware scanning failed for {Kind} upload from user {UserId}",
                kind,
                userId);
            return Failed(
                "Security scan is temporarily unavailable",
                retryable: true);
        }
    }

    private string GetAssetUrl(Guid assetId, bool thumbnail = false)
        => $"{_baseUrl}/api/media/assets/{assetId:D}"
            + (thumbnail ? "/thumbnail" : string.Empty);

    private static MediaUploadResult? ValidateUpload(
        IFormFile file,
        string extension,
        IReadOnlySet<string> allowedExtensions,
        long maximumSize,
        string invalidFormatError,
        string tooLargeError)
    {
        if (file.Length <= 0)
        {
            return Failed("File is empty");
        }

        if (string.IsNullOrWhiteSpace(extension)
            || !allowedExtensions.Contains(extension))
        {
            return Failed(invalidFormatError);
        }

        if (file.Length > maximumSize)
        {
            return Failed(tooLargeError);
        }

        return null;
    }

    private static MediaUploadResult Failed(
        string error,
        bool retryable = false)
        => new()
        {
            Success = false,
            Error = error,
            Retryable = retryable,
        };

    private static MediaUploadResult UnsupportedImageContent()
        => new()
        {
            Success = false,
            Error = "Image content does not match a supported image format",
        };

    private static string NormalizeOriginalFileName(string fileName)
    {
        var normalized = new string(
                Path.GetFileName(fileName)
                    .Where(character => !char.IsControl(character))
                    .ToArray())
            .Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return "attachment";
        }

        return normalized.Length <= 255 ? normalized : normalized[..255];
    }

    private static string GetTemporaryMediaPath(string extension)
        => Path.Combine(
            Path.GetTempPath(),
            $"messaging-media-{Guid.NewGuid():N}{extension.ToLowerInvariant()}");

    private static async Task CopyFormFileToPathAsync(
        IFormFile file,
        string path,
        CancellationToken cancellationToken)
    {
        await using var destination = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        await file.CopyToAsync(destination, cancellationToken);
        await destination.FlushAsync(cancellationToken);
    }

    private static FileStream OpenTemporaryMedia(string path)
        => new(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

    private void DeleteTemporaryFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Failed to remove temporary media file {TemporaryPath}",
                path);
        }
    }

}
