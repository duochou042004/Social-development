using System.ComponentModel.DataAnnotations;
using MessagingApp.Api.Models;

namespace MessagingApp.Api.DTOs;

// Validation for the auth request DTOs lives in Validators/AuthRequestValidators.cs
// (FluentValidation), which is the single source of truth for these inputs.
public class SendOtpRequest
{
    public string Email { get; set; } = string.Empty;
}

public class RegisterRequest
{
    public string Email { get; set; } = string.Empty;
    public string Otp { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
}

public class LoginRequest
{
    public string Email { get; set; } = string.Empty;
    public string Otp { get; set; } = string.Empty;
}

public class AuthResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public UserDto User { get; set; } = null!;
}

/// <summary>The account owner's own data. Responses about other users use <see cref="PublicUserDto"/> (F-09).</summary>
public class UserDto
{
    public Guid Id { get; set; }
    public string? Email { get; set; }
    public string PhoneNumber { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastSeenAt { get; set; }
    public bool ShowReadReceipts { get; set; } = true;
    public bool ShowLastSeen { get; set; } = true;
}

/// <summary>What any signed-in user may see of another user: no email, no phone (F-09, D-45).</summary>
public class PublicUserDto
{
    public Guid Id { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastSeenAt { get; set; }
    public bool ShowReadReceipts { get; set; } = true;
    public bool ShowLastSeen { get; set; } = true;

    public static PublicUserDto From(User user) => new()
    {
        Id = user.Id,
        DisplayName = user.DisplayName,
        AvatarUrl = user.AvatarUrl,
        CreatedAt = user.CreatedAt,
        LastSeenAt = user.ShowLastSeen ? user.LastSeenAt : null,
        ShowReadReceipts = user.ShowReadReceipts,
        ShowLastSeen = user.ShowLastSeen
    };
}

public class UpdateProfileRequest
{
    [Required]
    [StringLength(100, MinimumLength = 2)]
    public string DisplayName { get; set; } = string.Empty;
}

public class UpdatePrivacySettingsRequest
{
    public bool? ShowReadReceipts { get; set; }
    public bool? ShowLastSeen { get; set; }
}
