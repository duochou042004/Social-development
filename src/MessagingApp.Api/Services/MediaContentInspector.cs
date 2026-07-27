using System.IO.Compression;
using System.Text;

namespace MessagingApp.Api.Services;

internal static class MediaContentInspector
{
    private static readonly byte[] OleCompoundFileSignature =
        [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];
    private static readonly byte[] PdfSignature = "%PDF-"u8.ToArray();
    private static readonly byte[] IsoBaseMediaMarker = "ftyp"u8.ToArray();
    private static readonly byte[] RiffSignature = "RIFF"u8.ToArray();
    private static readonly byte[] AviSignature = "AVI "u8.ToArray();
    private static readonly byte[] WaveSignature = "WAVE"u8.ToArray();
    private static readonly byte[] EbmlSignature = [0x1A, 0x45, 0xDF, 0xA3];
    private static readonly byte[] Id3Signature = "ID3"u8.ToArray();
    private static readonly byte[] OggSignature = "OggS"u8.ToArray();
    private static readonly byte[] AdifSignature = "ADIF"u8.ToArray();
    private static readonly byte[] Rar4Signature =
        [0x52, 0x61, 0x72, 0x21, 0x1A, 0x07, 0x00];
    private static readonly byte[] Rar5Signature =
        [0x52, 0x61, 0x72, 0x21, 0x1A, 0x07, 0x01, 0x00];

    public static async Task<bool> MatchesExtensionAsync(
        Stream stream,
        string extension,
        CancellationToken cancellationToken = default)
    {
        if (!stream.CanRead || !stream.CanSeek)
        {
            return false;
        }

        try
        {
            stream.Position = 0;
            var header = new byte[(int)Math.Min(stream.Length, 1024)];
            var bytesRead = await ReadUpToAsync(
                stream,
                header,
                cancellationToken);
            var normalizedExtension = extension.ToLowerInvariant();

            return normalizedExtension switch
            {
                ".pdf" => Contains(header, bytesRead, PdfSignature),
                ".doc" or ".xls" or ".ppt" =>
                    StartsWith(header, bytesRead, OleCompoundFileSignature),
                ".docx" => IsOfficePackage(stream, "word/"),
                ".xlsx" => IsOfficePackage(stream, "xl/"),
                ".pptx" => IsOfficePackage(stream, "ppt/"),
                ".zip" => IsZipArchive(stream),
                ".rar" => IsRar(header, bytesRead),
                ".txt" => await IsTextAsync(stream, cancellationToken),
                ".mp4" or ".mov" or ".m4a" =>
                    IsIsoBaseMedia(header, bytesRead),
                ".avi" => IsRiffType(header, bytesRead, AviSignature),
                ".mkv" or ".webm" =>
                    StartsWith(header, bytesRead, EbmlSignature),
                ".mp3" => StartsWith(header, bytesRead, Id3Signature)
                    || (bytesRead >= 2
                        && header[0] == 0xFF
                        && (header[1] & 0xE0) == 0xE0),
                ".ogg" => StartsWith(header, bytesRead, OggSignature),
                ".wav" => IsRiffType(header, bytesRead, WaveSignature),
                ".aac" => StartsWith(header, bytesRead, AdifSignature)
                    || (bytesRead >= 2
                        && header[0] == 0xFF
                        && (header[1] & 0xF6) == 0xF0),
                _ => false,
            };
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
        finally
        {
            stream.Position = 0;
        }
    }

    private static bool IsIsoBaseMedia(byte[] content, int length)
        => length >= 12
           && content.AsSpan(4, 4).SequenceEqual(IsoBaseMediaMarker);

    private static bool IsRiffType(
        byte[] content,
        int length,
        byte[] expectedType)
        => length >= 12
           && StartsWith(content, length, RiffSignature)
           && content.AsSpan(8, 4).SequenceEqual(expectedType);

    private static bool IsRar(byte[] content, int length)
        => StartsWith(content, length, Rar4Signature)
           || StartsWith(content, length, Rar5Signature);

    private static bool IsZipArchive(Stream stream)
    {
        stream.Position = 0;
        using var archive = new ZipArchive(
            stream,
            ZipArchiveMode.Read,
            leaveOpen: true);
        _ = archive.Entries.Count;
        return true;
    }

    private static bool IsOfficePackage(Stream stream, string contentRoot)
    {
        stream.Position = 0;
        using var archive = new ZipArchive(
            stream,
            ZipArchiveMode.Read,
            leaveOpen: true);
        var hasContentTypes = false;
        var hasExpectedRoot = false;
        foreach (var entry in archive.Entries)
        {
            var name = entry.FullName.Replace('\\', '/');
            hasContentTypes |= name.Equals(
                "[Content_Types].xml",
                StringComparison.OrdinalIgnoreCase);
            hasExpectedRoot |= name.StartsWith(
                contentRoot,
                StringComparison.OrdinalIgnoreCase);
            if (hasContentTypes && hasExpectedRoot)
            {
                return true;
            }
        }

        return false;
    }

    private static async Task<bool> IsTextAsync(
        Stream stream,
        CancellationToken cancellationToken)
    {
        stream.Position = 0;
        using var reader = new StreamReader(
            stream,
            new UTF8Encoding(
                encoderShouldEmitUTF8Identifier: false,
                throwOnInvalidBytes: true),
            detectEncodingFromByteOrderMarks: true,
            bufferSize: 4096,
            leaveOpen: true);
        var buffer = new char[4096];
        while (true)
        {
            var count = await reader.ReadAsync(
                buffer.AsMemory(),
                cancellationToken);
            if (count == 0)
            {
                return true;
            }

            if (buffer.AsSpan(0, count).Contains('\0'))
            {
                return false;
            }
        }
    }

    private static bool StartsWith(
        byte[] content,
        int length,
        byte[] marker)
        => length >= marker.Length
           && content.AsSpan(0, marker.Length).SequenceEqual(marker);

    private static bool Contains(
        byte[] content,
        int length,
        byte[] marker)
        => content.AsSpan(0, length).IndexOf(marker) >= 0;

    private static async Task<int> ReadUpToAsync(
        Stream stream,
        Memory<byte> destination,
        CancellationToken cancellationToken)
    {
        var total = 0;
        while (total < destination.Length)
        {
            var read = await stream.ReadAsync(
                destination[total..],
                cancellationToken);
            if (read == 0)
            {
                break;
            }

            total += read;
        }

        return total;
    }
}
