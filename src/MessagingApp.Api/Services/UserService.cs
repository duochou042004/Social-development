using Microsoft.EntityFrameworkCore;
using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using MessagingApp.Api.DTOs;

namespace MessagingApp.Api.Services;

public interface IUserService
{
    Task<UserDto?> GetUserByIdAsync(Guid userId);
    Task<UserDto?> UpdateProfileAsync(Guid userId, UpdateProfileRequest request);
    Task<List<UserDto>> SearchUsersAsync(string query);
    Task UpdateLastSeenAsync(Guid userId);
    Task<string> UploadAvatarAsync(Guid userId, IFormFile file);
    Task<UserDto?> UpdatePrivacyAsync(Guid userId, UpdatePrivacySettingsRequest request);
}

public class UserService : IUserService
{
    private readonly MessagingDbContext _dbContext;
    private readonly ILogger<UserService> _logger;

    public UserService(MessagingDbContext dbContext, ILogger<UserService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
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

    public async Task<List<UserDto>> SearchUsersAsync(string query)
    {
        var users = await _dbContext.Users
            .Where(u => u.PhoneNumber.Contains(query) || u.DisplayName.Contains(query) || (u.Email != null && u.Email.Contains(query)))
            .Take(20)
            .ToListAsync();

        return users.Select(u => new UserDto
        {
            Id = u.Id,
            Email = u.Email,
            PhoneNumber = u.PhoneNumber,
            DisplayName = u.DisplayName,
            AvatarUrl = u.AvatarUrl,
            CreatedAt = u.CreatedAt,
            LastSeenAt = u.ShowLastSeen ? u.LastSeenAt : null,
            ShowReadReceipts = u.ShowReadReceipts,
            ShowLastSeen = u.ShowLastSeen
        }).ToList();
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

    public async Task<string> UploadAvatarAsync(Guid userId, IFormFile file)
    {
        var user = await _dbContext.Users.FindAsync(userId);
        if (user == null)
        {
            throw new Exception("User not found");
        }

        // Delete old avatar if exists
        if (!string.IsNullOrEmpty(user.AvatarUrl))
        {
            var oldFilePath = Path.Combine("wwwroot", user.AvatarUrl.TrimStart('/'));
            if (File.Exists(oldFilePath))
            {
                File.Delete(oldFilePath);
                _logger.LogInformation("Deleted old avatar: {OldFilePath}", oldFilePath);
            }
        }

        // Generate unique filename
        var fileName = $"{userId}_{Guid.NewGuid()}{Path.GetExtension(file.FileName)}";
        var avatarDirectory = Path.Combine("wwwroot", "avatars");
        var filePath = Path.Combine(avatarDirectory, fileName);

        // Ensure directory exists
        Directory.CreateDirectory(avatarDirectory);

        // Save file
        using (var stream = new FileStream(filePath, FileMode.Create))
        {
            await file.CopyToAsync(stream);
        }

        // Update user avatar URL
        var avatarUrl = $"/avatars/{fileName}";
        user.AvatarUrl = avatarUrl;
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Avatar uploaded for user {UserId}: {AvatarUrl}", userId, avatarUrl);

        return avatarUrl;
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
