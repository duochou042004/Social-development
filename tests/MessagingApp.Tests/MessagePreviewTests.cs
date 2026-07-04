using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using Xunit;

namespace MessagingApp.Tests;

public class MessagePreviewTests
{
    [Theory]
    [InlineData("image", "Sent a photo")]
    [InlineData("video", "Sent a video")]
    [InlineData("voice", "Sent a voice message")]
    [InlineData("sticker", "Sent a sticker")]
    [InlineData("gif", "Sent a GIF")]
    public void MediaTypes_UseFixedLabels(string type, string expected)
        => Assert.Equal(expected, MessagePreview.Build(new Message { Type = type }));

    [Fact]
    public void File_IncludesFileNameWhenPresent()
    {
        Assert.Equal("Sent a file", MessagePreview.Build(new Message { Type = "file" }));
        Assert.Equal("Sent a file: report.pdf",
            MessagePreview.Build(new Message { Type = "file", Metadata = new MessageMetadata { FileName = "report.pdf" } }));
    }

    [Fact]
    public void Text_UsesContentOrFallback()
    {
        Assert.Equal("Hello", MessagePreview.Build(new Message { Type = "text", Content = "Hello" }));
        Assert.Equal("New message", MessagePreview.Build(new Message { Type = "text", Content = "   " }));
    }

    [Fact]
    public void Text_LongerThan120IsTruncatedWithEllipsis()
    {
        var content = new string('a', 200);
        var preview = MessagePreview.Build(new Message { Type = "text", Content = content });

        Assert.Equal(120, preview.Length);
        Assert.EndsWith("...", preview);
    }
}
