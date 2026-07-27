using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Formats.Jpeg;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using MessagingApp.Api.Configuration;

namespace MessagingApp.Api.Services;

public interface IMediaService
{
    Task<MediaUploadResult> UploadImageAsync(IFormFile file, Guid userId);
    Task<MediaUploadResult> UploadVideoAsync(IFormFile file, Guid userId);
    Task<MediaUploadResult> UploadAudioAsync(IFormFile file, Guid userId);
    Task<MediaUploadResult> UploadFileAsync(IFormFile file, Guid userId);
    Task<bool> DeleteMediaAsync(string mediaPath, Guid userId);
    string GetMediaPath(string relativePath);
}

public class MediaUploadResult
{
    public bool Success { get; set; }
    public string? MediaUrl { get; set; }
    public string? ThumbnailUrl { get; set; }
    public string? FileName { get; set; }
    public long? Size { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public int? Duration { get; set; }
    public string? MimeType { get; set; }
    public string? Error { get; set; }
}

public class MediaService : IMediaService
{
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<MediaService> _logger;
    private readonly string _mediaRoot;
    private readonly string _baseUrl;

    // Allowed file extensions
    private readonly HashSet<string> _imageExtensions = new(StringComparer.OrdinalIgnoreCase) 
        { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp" };
    private readonly HashSet<string> _videoExtensions = new(StringComparer.OrdinalIgnoreCase) 
        { ".mp4", ".mov", ".avi", ".mkv", ".webm" };
    private readonly HashSet<string> _audioExtensions = new(StringComparer.OrdinalIgnoreCase) 
        { ".mp3", ".m4a", ".ogg", ".wav", ".aac", ".webm" };
    private readonly HashSet<string> _documentExtensions = new(StringComparer.OrdinalIgnoreCase) 
        { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".zip", ".rar" };

    // Size limits
    private const long MaxImageSize = 10 * 1024 * 1024; // 10MB
    private const long MaxVideoSize = 100 * 1024 * 1024; // 100MB
    private const long MaxAudioSize = 25 * 1024 * 1024; // 25MB
    private const long MaxFileSize = 100 * 1024 * 1024; // 100MB

    public MediaService(IWebHostEnvironment env, ILogger<MediaService> logger, IConfiguration config)
    {
        _env = env;
        _logger = logger;
        _mediaRoot = Path.Combine(_env.WebRootPath, "media");
        _baseUrl = (config[$"{DeploymentSettings.SectionName}:PublicBaseUrl"]
            ?? DeploymentSettings.DefaultPublicBaseUrl).TrimEnd('/');

        // Ensure directories exist
        EnsureDirectoriesExist();
    }

    private void EnsureDirectoriesExist()
    {
        var directories = new[] { "images", "thumbnails", "videos", "audio", "files" };
        foreach (var dir in directories)
        {
            var path = Path.Combine(_mediaRoot, dir);
            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
            }
        }

        EnsureVideoPlaceholderExists();
    }

    private void EnsureVideoPlaceholderExists()
    {
        var placeholderPath = Path.Combine(_mediaRoot, "thumbnails", "video_placeholder.svg");
        if (File.Exists(placeholderPath)) return;

        const string svg = """
            <svg xmlns="http://www.w3.org/2000/svg" width="640" height="360" viewBox="0 0 640 360">
              <rect width="640" height="360" rx="28" fill="#111827"/>
              <circle cx="320" cy="180" r="64" fill="#FDE68A"/>
              <path d="M300 142 L300 218 L362 180 Z" fill="#111827"/>
              <text x="320" y="300" text-anchor="middle" font-family="Arial, sans-serif" font-size="28" font-weight="700" fill="#F9FAFB">Video</text>
            </svg>
            """;

        File.WriteAllText(placeholderPath, svg);
    }

    public async Task<MediaUploadResult> UploadImageAsync(IFormFile file, Guid userId)
    {
        try
        {
            var ext = Path.GetExtension(file.FileName);
            if (!_imageExtensions.Contains(ext))
            {
                return new MediaUploadResult { Success = false, Error = "Invalid image format" };
            }

            if (file.Length > MaxImageSize)
            {
                return new MediaUploadResult { Success = false, Error = "Image too large (max 10MB)" };
            }

            var fileName = $"{userId}_{Guid.NewGuid()}{ext}";
            var imagePath = Path.Combine(_mediaRoot, "images", fileName);
            var thumbPath = Path.Combine(_mediaRoot, "thumbnails", $"thumb_{fileName}");

            int width, height;

            // Save original image and create thumbnail
            using (var stream = file.OpenReadStream())
            using (var image = await Image.LoadAsync(stream))
            {
                width = image.Width;
                height = image.Height;

                // Save original
                await image.SaveAsync(imagePath);

                // Create thumbnail (max 300x300)
                var thumbWidth = Math.Min(300, width);
                var thumbHeight = (int)((double)height / width * thumbWidth);
                image.Mutate(x => x.Resize(thumbWidth, thumbHeight));
                await image.SaveAsync(thumbPath, new JpegEncoder { Quality = 80 });
            }

            _logger.LogInformation("Image uploaded: {FileName} by user {UserId}", fileName, userId);

            return new MediaUploadResult
            {
                Success = true,
                MediaUrl = $"{_baseUrl}/media/images/{fileName}",
                ThumbnailUrl = $"{_baseUrl}/media/thumbnails/thumb_{fileName}",
                FileName = file.FileName,
                Size = file.Length,
                Width = width,
                Height = height,
                MimeType = file.ContentType
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading image");
            return new MediaUploadResult { Success = false, Error = "Failed to upload image" };
        }
    }

    public async Task<MediaUploadResult> UploadVideoAsync(IFormFile file, Guid userId)
    {
        try
        {
            var ext = Path.GetExtension(file.FileName);
            if (!_videoExtensions.Contains(ext))
            {
                return new MediaUploadResult { Success = false, Error = "Invalid video format" };
            }

            if (file.Length > MaxVideoSize)
            {
                return new MediaUploadResult { Success = false, Error = "Video too large (max 100MB)" };
            }

            var fileName = $"{userId}_{Guid.NewGuid()}{ext}";
            var videoPath = Path.Combine(_mediaRoot, "videos", fileName);

            // Save video
            using (var stream = new FileStream(videoPath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            var duration = await TryReadMediaDurationAsync(videoPath);
            var thumbUrl = $"{_baseUrl}/media/thumbnails/video_placeholder.svg";

            _logger.LogInformation("Video uploaded: {FileName} by user {UserId}", fileName, userId);

            return new MediaUploadResult
            {
                Success = true,
                MediaUrl = $"{_baseUrl}/media/videos/{fileName}",
                ThumbnailUrl = thumbUrl,
                FileName = file.FileName,
                Size = file.Length,
                MimeType = file.ContentType,
                Duration = duration
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading video");
            return new MediaUploadResult { Success = false, Error = "Failed to upload video" };
        }
    }

    public async Task<MediaUploadResult> UploadAudioAsync(IFormFile file, Guid userId)
    {
        try
        {
            var ext = Path.GetExtension(file.FileName);
            if (!_audioExtensions.Contains(ext))
            {
                return new MediaUploadResult { Success = false, Error = "Invalid audio format" };
            }

            if (file.Length > MaxAudioSize)
            {
                return new MediaUploadResult { Success = false, Error = "Audio too large (max 25MB)" };
            }

            var fileName = $"{userId}_{Guid.NewGuid()}{ext}";
            var audioPath = Path.Combine(_mediaRoot, "audio", fileName);

            // Save audio
            using (var stream = new FileStream(audioPath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            var duration = await TryReadMediaDurationAsync(audioPath);

            _logger.LogInformation("Audio uploaded: {FileName} by user {UserId}", fileName, userId);

            return new MediaUploadResult
            {
                Success = true,
                MediaUrl = $"{_baseUrl}/media/audio/{fileName}",
                FileName = file.FileName,
                Size = file.Length,
                MimeType = file.ContentType,
                Duration = duration
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading audio");
            return new MediaUploadResult { Success = false, Error = "Failed to upload audio" };
        }
    }

    public async Task<MediaUploadResult> UploadFileAsync(IFormFile file, Guid userId)
    {
        try
        {
            var ext = Path.GetExtension(file.FileName);

            // Only accept an explicit whitelist of document types. Arbitrary
            // extensions (e.g. .html, .svg, .exe) are rejected so uploads cannot be
            // served back as executable/inline content.
            if (string.IsNullOrWhiteSpace(ext) || !_documentExtensions.Contains(ext))
            {
                return new MediaUploadResult { Success = false, Error = "File type not allowed" };
            }

            if (file.Length > MaxFileSize)
            {
                return new MediaUploadResult { Success = false, Error = "File too large (max 100MB)" };
            }

            var fileName = $"{userId}_{Guid.NewGuid()}{ext}";
            var filePath = Path.Combine(_mediaRoot, "files", fileName);

            // Save file
            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            _logger.LogInformation("File uploaded: {FileName} by user {UserId}", fileName, userId);

            return new MediaUploadResult
            {
                Success = true,
                MediaUrl = $"{_baseUrl}/media/files/{fileName}",
                FileName = file.FileName,
                Size = file.Length,
                MimeType = file.ContentType
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading file");
            return new MediaUploadResult { Success = false, Error = "Failed to upload file" };
        }
    }

    public Task<bool> DeleteMediaAsync(string mediaPath, Guid userId)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(mediaPath)) return Task.FromResult(false);

            var normalized = mediaPath.Replace('\\', '/').Trim('/');
            if (normalized.StartsWith("media/", StringComparison.OrdinalIgnoreCase))
            {
                normalized = normalized["media/".Length..];
            }

            var segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length != 2) return Task.FromResult(false);

            var directory = segments[0];
            var fileName = segments[1];
            var allowedDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "images", "thumbnails", "videos", "audio", "files"
            };
            if (!allowedDirectories.Contains(directory)
                || Path.GetFileName(fileName) != fileName)
            {
                return Task.FromResult(false);
            }

            var expectedPrefix = directory.Equals("thumbnails", StringComparison.OrdinalIgnoreCase)
                ? $"thumb_{userId:D}_"
                : $"{userId:D}_";
            if (!fileName.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(false);
            }

            var directoryPath = Path.GetFullPath(Path.Combine(_mediaRoot, directory));
            var fullPath = Path.GetFullPath(Path.Combine(directoryPath, fileName));
            var directoryPrefix = directoryPath.TrimEnd(Path.DirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            if (!fullPath.StartsWith(directoryPrefix, StringComparison.Ordinal))
            {
                return Task.FromResult(false);
            }

            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
                _logger.LogInformation("Media deleted: {Path}", fullPath);
                return Task.FromResult(true);
            }

            return Task.FromResult(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting media path {MediaPath}", mediaPath);
            return Task.FromResult(false);
        }
    }

    public string GetMediaPath(string relativePath)
    {
        return Path.Combine(_mediaRoot, relativePath);
    }

    private List<int> GenerateFakeWaveform()
    {
        var random = new Random();
        return Enumerable.Range(0, 50).Select(_ => random.Next(10, 100)).ToList();
    }

    private async Task<int> TryReadMediaDurationAsync(string filePath)
    {
        try
        {
            using var process = new Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = "ffprobe",
                Arguments = $"-v error -show_entries format=duration -of default=noprint_wrappers=1:nokey=1 \"{filePath}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            process.Start();
            var output = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();

            if (process.ExitCode == 0 && double.TryParse(output.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds))
            {
                return Math.Max(0, (int)Math.Round(seconds));
            }
        }
        catch (Exception ex) when (ex is FileNotFoundException or Win32Exception or InvalidOperationException)
        {
            _logger.LogDebug("ffprobe is unavailable; media duration will be omitted for {FilePath}", filePath);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read media duration for {FilePath}", filePath);
        }

        return 0;
    }
}
