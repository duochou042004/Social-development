using MessagingApp.Api.Models;

namespace MessagingApp.Api.Services;

public interface IMediaService
{
    Task<MediaUploadResult> UploadImageAsync(
        IFormFile file,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<MediaUploadResult> UploadVideoAsync(
        IFormFile file,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<MediaUploadResult> UploadAudioAsync(
        IFormFile file,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<MediaUploadResult> UploadFileAsync(
        IFormFile file,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<MediaAsset?> GetAssetAsync(
        Guid assetId,
        CancellationToken cancellationToken = default);

    Task<bool> CopyAssetAsync(
        MediaAsset asset,
        bool thumbnail,
        Stream destination,
        long offset,
        long length,
        CancellationToken cancellationToken = default);

    Task<MediaAssetDeleteResult> DeleteAssetAsync(
        Guid assetId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteMediaAsync(string mediaPath, Guid userId);
    string GetMediaPath(string relativePath);
}

public enum MediaAssetDeleteResult
{
    Deleted,
    NotFound,
    StorageUnavailable,
}

public sealed class MediaUploadResult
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
    public bool Retryable { get; set; }
}
