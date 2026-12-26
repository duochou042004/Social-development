using Microsoft.EntityFrameworkCore;
using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using MessagingApp.Api.DTOs;

namespace MessagingApp.Api.Services;

public interface IUserService
{
    Task<UserDto?> GetUserByIdAsync(Guid userId);
    Task<PublicUserDto?> GetPublicUserByIdAsync(Guid userId);
    Task<UserDto?> UpdateProfileAsync(Guid userId, UpdateProfileRequest request);
    Task<List<PublicUserDto>> SearchUsersAsync(string query);
    Task UpdateLastSeenAsync(Guid userId);
    Task<string> UploadAvatarAsync(
        Guid userId,
        IFormFile file,
        CancellationToken cancellationToken = default);
    Task<UserDto?> UpdatePrivacyAsync(Guid userId, UpdatePrivacySettingsRequest request);
}

public class UserService : IUserService
{
    private readonly MessagingDbContext _dbContext;
    private readonly ILogger<UserService> _logger;
    private readonly IMediaService _mediaService;
    private readonly IWebHostEnvironment _environment;

    public UserService(
        MessagingDbContext dbContext,
        ILogger<UserService> logger,
        IMediaService mediaService,
        IWebHostEnvironment environment)
    {
        _dbContext = dbContext;
        _logger = logger;
        _mediaService = mediaService;
        _environment = environment;
    }

    public async Task<UserDto?> GetUserByIdAsync(Guid userId)
    {
        var user = await _dbContext.Users.FindAsync(userId);

        if (user == null)
        {
            return null;
        }

        return new UserDto
        {
            Id = user.Id,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            DisplayName = user.DisplayName,
            AvatarUrl = user.AvatarUrl,
            CreatedAt = user.CreatedAt,
            LastSeenAt = user.LastSeenAt,
            ShowReadReceipts = user.ShowReadReceipts,
            ShowLastSeen = user.ShowLastSeen
        };
    }

    public async Task<PublicUserDto?> GetPublicUserByIdAsync(Guid userId)
    {
        var user = await _dbContext.Users.FindAsync(userId);
        return user == null ? null : PublicUserDto.From(user);
    }

    public async Task<UserDto?> UpdateProfileAsync(Guid userId, UpdateProfileRequest request)
    {
        var user = await _dbContext.Users.FindAsync(userId);

        if (user == null)
        {
            _logger.LogWarning("User not found: {UserId}", userId);
            return null;
        }

        user.DisplayName = request.DisplayName;
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Profile updated for user: {UserId}", userId);

        return new UserDto
        {
            Id = user.Id,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            DisplayName = user.DisplayName,
            AvatarUrl = user.AvatarUrl,
            CreatedAt = user.CreatedAt,
            LastSeenAt = user.ShowLastSeen ? user.LastSeenAt : null,
            ShowReadReceipts = user.ShowReadReceipts,
            ShowLastSeen = user.ShowLastSeen
        };
    }

    public async Task<List<PublicUserDto>> SearchUsersAsync(string query)
    {
        // Emails are stored normalized. Matching a part of an email or phone would let any user collect them (F-09).
        var text = query.Trim();
        var email = text.ToLowerInvariant();
        var users = await _dbContext.Users
            .Where(u => u.DisplayName.Contains(text) || u.Email == email)
            .Take(20)
            .ToListAsync();

        return users.Select(PublicUserDto.From).ToList();
    }

    public async Task UpdateLastSeenAsync(Guid userId)
    {
        var user = await _dbContext.Users.FindAsync(userId);
        if (user != null)
        {
            user.LastSeenAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync();
        }
    }

    public async Task<string> UploadAvatarAsync(
        Guid userId,
        IFormFile file,
        CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users.FindAsync(
            [userId],
            cancellationToken);
        if (user == null)
        {
            throw new KeyNotFoundException("User not found");
        }

        var upload = await _mediaService.UploadImageAsync(
            file,
            userId,
            cancellationToken);
        if (!upload.Success || string.IsNullOrWhiteSpace(upload.MediaUrl))
        {
            throw new AvatarUploadException(
                upload.Error ?? "Failed to upload avatar",
                upload.Retryable);
        }

        var previousAvatarUrl = user.AvatarUrl;
        user.AvatarUrl = upload.MediaUrl;
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            user.AvatarUrl = previousAvatarUrl;
            await TryDeleteDurableAvatarAsync(upload.MediaUrl, userId);
            throw;
        }

        await TryDeletePreviousAvatarAsync(
            previousAvatarUrl,
            userId,
            cancellationToken);

        _logger.LogInformation(
            "Avatar uploaded for user {UserId}: {AvatarUrl}",
            userId,
            upload.MediaUrl);

        return upload.MediaUrl;
    }

    private async Task TryDeletePreviousAvatarAsync(
        string? avatarUrl,
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(avatarUrl))
        {
            return;
        }

        if (TryGetDurableAssetId(avatarUrl, out var assetId))
        {
            try
            {
                var result = await _mediaService.DeleteAssetAsync(
                    assetId,
                    userId,
                    cancellationToken);
                if (result == MediaAssetDeleteResult.StorageUnavailable)
                {
                    _logger.LogWarning(
                        "Previous avatar asset {AssetId} is hidden but awaits storage cleanup",
                        assetId);
                }
            }
            catch (Exception exception)
            {
                _logger.LogWarning(
                    exception,
                    "Failed to clean up previous avatar asset {AssetId}",
                    assetId);
            }

            return;
        }

        TryDeleteLegacyAvatar(avatarUrl);
    }

    private async Task TryDeleteDurableAvatarAsync(
        string avatarUrl,
        Guid userId)
    {
        if (!TryGetDurableAssetId(avatarUrl, out var assetId))
        {
            return;
        }

        try
        {
            await _mediaService.DeleteAssetAsync(assetId, userId);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Failed to roll back avatar asset {AssetId}",
                assetId);
        }
    }

    private void TryDeleteLegacyAvatar(string avatarUrl)
    {
        const string prefix = "/avatars/";
        if (!avatarUrl.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var fileName = avatarUrl[prefix.Length..];
        if (string.IsNullOrWhiteSpace(fileName)
            || fileName != Path.GetFileName(fileName))
        {
            return;
        }

        try
        {
            var path = Path.Combine(
                _environment.WebRootPath,
                "avatars",
                fileName);
            if (File.Exists(path))
            {
                File.Delete(path);
                _logger.LogInformation(
                    "Deleted previous legacy avatar {FileName}",
                    fileName);
            }
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Failed to remove previous legacy avatar {FileName}",
                fileName);
        }
    }

    private static bool TryGetDurableAssetId(
        string avatarUrl,
        out Guid assetId)
    {
        assetId = default;
        var path = Uri.TryCreate(avatarUrl, UriKind.Absolute, out var absolute)
            ? absolute.AbsolutePath
            : avatarUrl.Split('?', '#')[0];
        const string prefix = "/api/media/assets/";
        return path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && Guid.TryParse(path[prefix.Length..].TrimEnd('/'), out assetId);
    }

    public async Task<UserDto?> UpdatePrivacyAsync(Guid userId, UpdatePrivacySettingsRequest request)
    {
        var user = await _dbContext.Users.FindAsync(userId);
        if (user == null) return null;

        if (request.ShowReadReceipts.HasValue) user.ShowReadReceipts = request.ShowReadReceipts.Value;
        if (request.ShowLastSeen.HasValue) user.ShowLastSeen = request.ShowLastSeen.Value;

        await _dbContext.SaveChangesAsync();
        _logger.LogInformation("Privacy settings updated for user: {UserId}", userId);

        return new UserDto
        {
            Id = user.Id,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            DisplayName = user.DisplayName,
            AvatarUrl = user.AvatarUrl,
            CreatedAt = user.CreatedAt,
            LastSeenAt = user.LastSeenAt,
            ShowReadReceipts = user.ShowReadReceipts,
            ShowLastSeen = user.ShowLastSeen,
        };
    }
}

public sealed class AvatarUploadException : Exception
{
    public bool Retryable { get; }

    public AvatarUploadException(string message, bool retryable)
        : base(message)
    {
        Retryable = retryable;
    }
}
