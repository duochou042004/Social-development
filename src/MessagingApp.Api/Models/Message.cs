using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MessagingApp.Api.Models;

public class Message
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    [BsonElement("tempId")]
    public string? TempId { get; set; }

    [BsonElement("conversationId")]
    [BsonRepresentation(BsonType.String)]
    public Guid ConversationId { get; set; }

    [BsonElement("groupId")]
    [BsonRepresentation(BsonType.String)]
    [BsonIgnoreIfDefault]
    public Guid? GroupId { get; set; }

    [BsonElement("senderId")]
    [BsonRepresentation(BsonType.String)]
    public Guid SenderId { get; set; }

    [BsonElement("content")]
    public string? Content { get; set; }

    [BsonElement("type")]
    public string Type { get; set; } = "text"; // text, image, video, voice, sticker, gif, file

    [BsonElement("mediaUrl")]
    public string? MediaUrl { get; set; }

    [BsonElement("thumbnailUrl")]
    public string? ThumbnailUrl { get; set; }

    [BsonElement("metadata")]
    public MessageMetadata? Metadata { get; set; }

    [BsonElement("replyTo")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? ReplyToMessageId { get; set; }

    [BsonElement("reactions")]
    [BsonIgnoreIfNull]
    public List<MessageReaction>? Reactions { get; set; } = new();

    [BsonElement("status")]
    public string Status { get; set; } = "sent"; // sent, delivered, read

    [BsonElement("deliveredTo")]
    [BsonIgnoreIfNull]
    public List<Guid>? DeliveredTo { get; set; } = new();

    [BsonElement("isEdited")]
    public bool IsEdited { get; set; } = false;

    [BsonElement("editedAt")]
    public DateTime? EditedAt { get; set; }

    [BsonElement("isForwarded")]
    public bool IsForwarded { get; set; } = false;

    [BsonElement("mentions")]
    [BsonIgnoreIfNull]
    public List<Guid>? Mentions { get; set; } = new();

    [BsonElement("isPinned")]
    public bool IsPinned { get; set; }

    [BsonElement("isSystemMessage")]
    public bool IsSystemMessage { get; set; }

    [BsonElement("systemMessageType")]
    public string? SystemMessageType { get; set; }

    [BsonElement("viewCount")]
    public int ViewCount { get; set; }

    [BsonElement("viewedBy")]
    [BsonIgnoreIfNull]
    public List<Guid>? ViewedBy { get; set; } = new();

    [BsonElement("deletedForUsers")]
    [BsonIgnoreIfNull]
    public List<Guid>? DeletedForUsers { get; set; } = new();

    [BsonElement("isDeletedForEveryone")]
    public bool IsDeletedForEveryone { get; set; } = false;

    [BsonElement("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [BsonElement("scheduledAt")]
    [BsonIgnoreIfNull]
    public DateTime? ScheduledAt { get; set; }

    [BsonElement("isScheduled")]
    public bool IsScheduled { get; set; } = false;

    [BsonElement("readAt")]
    public DateTime? ReadAt { get; set; }
}

public class MessageMetadata
{
    [BsonElement("duration")]
    public int? Duration { get; set; } // For video/voice in seconds

    [BsonElement("size")]
    public long? Size { get; set; } // File size in bytes

    [BsonElement("width")]
    public int? Width { get; set; } // For image/video

    [BsonElement("height")]
    public int? Height { get; set; } // For image/video

    [BsonElement("waveform")]
    public List<int>? Waveform { get; set; } // For voice messages

    [BsonElement("fileName")]
    public string? FileName { get; set; } // For file

    [BsonElement("mimeType")]
    public string? MimeType { get; set; }

    [BsonElement("albumId")]
    public string? AlbumId { get; set; }

    [BsonElement("albumIndex")]
    public int? AlbumIndex { get; set; }

    [BsonElement("albumTotal")]
    public int? AlbumTotal { get; set; }
}

public class MessageReaction
{
    [BsonElement("userId")]
    [BsonRepresentation(BsonType.String)]
    public Guid UserId { get; set; }

    [BsonElement("emoji")]
    public string Emoji { get; set; } = string.Empty;

    [BsonElement("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
