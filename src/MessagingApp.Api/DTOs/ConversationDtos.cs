using System.ComponentModel.DataAnnotations;

namespace MessagingApp.Api.DTOs;

public class CreateConversationRequest
{
    [Required]
    public Guid ParticipantUserId { get; set; }
}

public class ConversationDto
{
    public Guid Id { get; set; }
    public string Type { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public List<PublicUserDto> Participants { get; set; } = new();
    public MessageDto? LastMessage { get; set; }
    public int UnreadCount { get; set; }
    public Guid? GroupId { get; set; }
    public string? GroupName { get; set; }
    public string? GroupAvatarUrl { get; set; }
    public int? MemberCount { get; set; }
    public string? CurrentUserRole { get; set; }
}

public class ConversationListDto
{
    public Guid Id { get; set; }
    public string Type { get; set; } = string.Empty;
    public PublicUserDto? OtherUser { get; set; } // For 1-1 conversations
    public MessageDto? LastMessage { get; set; }
    public int UnreadCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public Guid? GroupId { get; set; }
    public string? GroupName { get; set; }
    public string? GroupAvatarUrl { get; set; }
    public int? MemberCount { get; set; }
    public string? CurrentUserRole { get; set; }
}
