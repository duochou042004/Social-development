using System.Text.Json.Serialization;
using System.ComponentModel.DataAnnotations;

namespace MessagingApp.Api.DTOs;

public class SendMessageRequest
{
    public const int MaxContentLength = 5000;
    public const int MaxClientIdLength = 128;

    [Required]
    public Guid ConversationId { get; set; }

    [StringLength(MaxContentLength)]
    public string? Content { get; set; }

    public string Type { get; set; } = "text";

    public string? MediaUrl { get; set; }
    public string? ThumbnailUrl { get; set; }
    public MessageMetadataDto? Metadata { get; set; }
    public string? ReplyToMessageId { get; set; }
    // Set only by the server's forward commands; never bound from client JSON (F-04).
    [JsonIgnore]
    public bool IsForwarded { get; set; } = false;
    // Client message ID: a retry with the same value returns the stored message (ADR-0003).
    [StringLength(MaxClientIdLength)]
    public string? TempId { get; set; }
    [MaxLength(100)]
    public List<Guid> Mentions { get; set; } = new();
}

public class MessageMetadataDto
{
    public int? Duration { get; set; }
    public long? Size { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public List<int>? Waveform { get; set; }
    public string? FileName { get; set; }
    public string? MimeType { get; set; }
    public string? AlbumId { get; set; }
    public int? AlbumIndex { get; set; }
    public int? AlbumTotal { get; set; }
}

public class MessageReactionDto
{
    public Guid UserId { get; set; }
    public string? UserDisplayName { get; set; }
    public string? UserAvatarUrl { get; set; }
    public string Emoji { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

// Result of the hub send methods. Sent means stored; Failed means not known to be stored (ADR-0003).
public sealed record SendAck(string? ClientMessageId, string? MessageId, string Status, DateTime? CreatedAt, string? Error)
{
    public const string Sent = "sent";
    public const string Failed = "failed";
}

// Result of the hub's ForwardMessages: Error is null when every target got the message, otherwise
// Refused holds the requested IDs that did not get it.
public sealed record ForwardResult(string? Error, List<string> Refused);

// Stable codes clients may branch on. Only ServerError is worth an automatic retry.
public static class SendAckErrors
{
    public const string Unauthenticated = "unauthenticated";
    public const string NotFound = "not_found";
    public const string Forbidden = "forbidden";
    public const string InvalidRequest = "invalid_request";
    public const string ServerError = "server_error";
}

public class MessageDto
{
    public string Id { get; set; } = string.Empty;
    public string? TempId { get; set; }
    public Guid ConversationId { get; set; }
    public Guid? GroupId { get; set; }
    public Guid SenderId { get; set; }
    public string? SenderDisplayName { get; set; }
    public string? SenderAvatarUrl { get; set; }
    public string? Content { get; set; }
    public string Type { get; set; } = string.Empty;
    public string? MediaUrl { get; set; }
    public string? ThumbnailUrl { get; set; }
    public MessageMetadataDto? Metadata { get; set; }
    public string? ReplyToMessageId { get; set; }
    public MessageDto? ReplyToMessage { get; set; }
    public List<MessageReactionDto> Reactions { get; set; } = new();
    public string Status { get; set; } = string.Empty;
    public bool IsEdited { get; set; }
    public DateTime? EditedAt { get; set; }
    public bool IsForwarded { get; set; }
    public List<Guid> Mentions { get; set; } = new();
    public bool IsPinned { get; set; }
    public bool IsSystemMessage { get; set; }
    public string? SystemMessageType { get; set; }
    public int ViewCount { get; set; }
    public List<Guid> ViewedBy { get; set; } = new();
    public bool IsDeletedForEveryone { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ScheduledAt { get; set; }
    public bool IsScheduled { get; set; }
    public DateTime? ReadAt { get; set; }
    // True when a retried send found its message already stored. Telling recipients was up to the
    // attempt that stored it.
    [JsonIgnore]
    public bool IsRetry { get; set; }
}

public class UpdateMessageStatusRequest
{
    [Required]
    public string MessageId { get; set; } = string.Empty;

    [Required]
    public string Status { get; set; } = string.Empty; // delivered or read
}

public class EditMessageRequest
{
    [Required]
    [StringLength(5000)]
    public string Content { get; set; } = string.Empty;
}

public class AddReactionRequest
{
    [Required]
    [StringLength(32)]
    public string Emoji { get; set; } = string.Empty;
}

public class ForwardMessageRequest
{
    [Required]
    [MaxLength(50)]
    public List<Guid> ConversationIds { get; set; } = new();
    [StringLength(SendMessageRequest.MaxContentLength)]
    public string? Comment { get; set; }
}

public class DeleteMessageRequest
{
    public bool DeleteForEveryone { get; set; } = false;
}
