using MessagingApp.Api.Models;

namespace MessagingApp.Api.Services;

// Builds the short human-readable preview used in notifications/conversation
// lists. Pure and testable; extracted from MessageService.
public static class MessagePreview
{
    private const int MaxLength = 120;

    public static string Build(Message message) => message.Type switch
    {
        "image" => "Sent a photo",
        "video" => "Sent a video",
        "voice" => "Sent a voice message",
        "sticker" => "Sent a sticker",
        "gif" => "Sent a GIF",
        "file" => $"Sent a file{(string.IsNullOrEmpty(message.Metadata?.FileName) ? string.Empty : ": " + message.Metadata.FileName)}",
        _ => string.IsNullOrWhiteSpace(message.Content)
            ? "New message"
            : (message.Content!.Length > MaxLength ? message.Content[..(MaxLength - 3)] + "..." : message.Content),
    };
}
