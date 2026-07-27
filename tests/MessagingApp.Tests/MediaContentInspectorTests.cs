using System.IO.Compression;
using System.Text;
using MessagingApp.Api.Services;
using Xunit;

namespace MessagingApp.Tests;

public class MediaContentInspectorTests
{
    [Theory]
    [InlineData(".mp4", "000000186674797069736F6D")]
    [InlineData(".mov", "000000186674797071742020")]
    [InlineData(".avi", "524946460400000041564920")]
    [InlineData(".wav", "524946460400000057415645")]
    [InlineData(".ogg", "4F6767530002")]
    [InlineData(".aac", "41444946")]
    [InlineData(".mp3", "494433040000")]
    [InlineData(".webm", "1A45DFA39F42")]
    [InlineData(".rar", "526172211A070100")]
    public async Task MatchesExtension_AcceptsKnownSignatures(
        string extension,
        string hex)
    {
        await using var stream = new MemoryStream(
            Convert.FromHexString(hex));

        Assert.True(await MediaContentInspector.MatchesExtensionAsync(
            stream,
            extension));
    }

    [Fact]
    public async Task MatchesExtension_DistinguishesOfficePackageRoots()
    {
        await using var stream = CreateZip(
            ("[Content_Types].xml", "<Types />"),
            ("word/document.xml", "<document />"));

        Assert.True(await MediaContentInspector.MatchesExtensionAsync(
            stream,
            ".docx"));
        Assert.False(await MediaContentInspector.MatchesExtensionAsync(
            stream,
            ".xlsx"));
    }

    [Fact]
    public async Task MatchesExtension_RejectsBinaryDisguisedAsText()
    {
        await using var stream = new MemoryStream(
            [0x41, 0x00, 0x42]);

        Assert.False(await MediaContentInspector.MatchesExtensionAsync(
            stream,
            ".txt"));
    }

    private static MemoryStream CreateZip(
        params (string Name, string Content)[] files)
    {
        var output = new MemoryStream();
        using (var archive = new ZipArchive(
                   output,
                   ZipArchiveMode.Create,
                   leaveOpen: true))
        {
            foreach (var file in files)
            {
                var entry = archive.CreateEntry(file.Name);
                using var writer = new StreamWriter(
                    entry.Open(),
                    Encoding.UTF8,
                    leaveOpen: false);
                writer.Write(file.Content);
            }
        }

        output.Position = 0;
        return output;
    }
}
