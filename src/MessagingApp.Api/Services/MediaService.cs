using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Formats.Jpeg;

namespace MessagingApp.Api.Services;

public interface IMediaService
{
    Task<MediaUploadResult> UploadImageAsync(IFormFile file, Guid userId);
    Task<MediaUploadResult> UploadVideoAsync(IFormFile file, Guid userId);
    Task<MediaUploadResult> UploadAudioAsync(IFormFile file, Guid userId);
    Task<MediaUploadResult> UploadFileAsync(IFormFile file, Guid userId);
    Task<bool> DeleteMediaAsync(string mediaUrl);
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
        _baseUrl = config["BaseUrl"] ?? "http://localhost:5071";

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

            // TODO: Generate thumbnail from video using FFmpeg
            // For now, use a placeholder
            var thumbUrl = $"{_baseUrl}/media/thumbnails/video_placeholder.jpg";

            _logger.LogInformation("Video uploaded: {FileName} by user {UserId}", fileName, userId);

            return new MediaUploadResult
            {
                Success = true,
                MediaUrl = $"{_baseUrl}/media/videos/{fileName}",
                ThumbnailUrl = thumbUrl,
                FileName = file.FileName,
                Size = file.Length,
                MimeType = file.ContentType,
                // TODO: Extract duration using FFmpeg
                Duration = 0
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

            // TODO: Generate waveform data
            // For now, generate fake waveform
            var waveform = GenerateFakeWaveform();

            _logger.LogInformation("Audio uploaded: {FileName} by user {UserId}", fileName, userId);

            return new MediaUploadResult
            {
                Success = true,
                MediaUrl = $"{_baseUrl}/media/audio/{fileName}",
                FileName = file.FileName,
                Size = file.Length,
                MimeType = file.ContentType,
                // TODO: Extract duration using FFmpeg
                Duration = 0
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
            
            // Allow all file types but check size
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

    public Task<bool> DeleteMediaAsync(string mediaUrl)
    {
        try
        {
            if (string.IsNullOrEmpty(mediaUrl)) return Task.FromResult(false);

            // Extract relative path from URL
            var uri = new Uri(mediaUrl);
            var relativePath = uri.AbsolutePath.TrimStart('/');
            var fullPath = Path.Combine(_env.WebRootPath, relativePath);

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
            _logger.LogError(ex, "Error deleting media: {Url}", mediaUrl);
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
}
