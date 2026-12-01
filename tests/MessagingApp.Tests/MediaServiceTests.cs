using System.Text;
using System.IO.Compression;
using MessagingApp.Api.Configuration;
using MessagingApp.Api.Data;
using MessagingApp.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace MessagingApp.Tests;

public class MediaServiceTests
{
    [Theory]
    [InlineData("malware.exe")]
    [InlineData("page.html")]
    [InlineData("icon.svg")]
    [InlineData("noextension")]
    public async Task UploadFile_RejectsDisallowedExtensions(string fileName)
    {
        using var harness = new TestHarness();

        var result = await harness.Service.UploadFileAsync(
            CreateFile(fileName, "contents"),
            Guid.NewGuid());

        Assert.False(result.Success);
        Assert.Equal("File type not allowed", result.Error);
        Assert.Empty(harness.DbContext.MediaAssets);
    }

    [Theory]
    [InlineData("notes.txt", "text/plain")]
    [InlineData("report.pdf", "application/pdf")]
    [InlineData("archive.zip", "application/zip")]
    public async Task UploadFile_StoresDurableOwnershipRecord(
        string fileName,
        string expectedContentType)
    {
        using var harness = new TestHarness("https://api.example.test/");
        var ownerId = Guid.NewGuid();
        var payload = ValidContentFor(fileName);

        var result = await harness.Service.UploadFileAsync(
            CreateFile(fileName, payload),
            ownerId);

        Assert.True(result.Success);
        Assert.Equal(expectedContentType, result.MimeType);
        Assert.StartsWith(
            "https://api.example.test/api/media/assets/",
            result.MediaUrl);

        var asset = Assert.Single(harness.DbContext.MediaAssets);
        Assert.Equal(ownerId, asset.OwnerId);
        Assert.Equal(fileName, asset.OriginalFileName);
        Assert.Equal(expectedContentType, asset.ContentType);
        Assert.Null(asset.DeletedAt);

        await using var downloaded = new MemoryStream();
        var copied = await harness.Storage.CopyToAsync(
            asset.StorageKey,
            downloaded,
            offset: 0,
            length: asset.Size);
        Assert.True(copied);
        Assert.Equal(payload, downloaded.ToArray());
    }

    [Fact]
    public async Task UploadImage_RejectsExtensionSpoofedText()
    {
        using var harness = new TestHarness();

        var result = await harness.Service.UploadImageAsync(
            CreateFile("photo.jpg", "not an image"),
            Guid.NewGuid());

        Assert.False(result.Success);
        Assert.Contains("Image content", result.Error);
        Assert.Empty(harness.DbContext.MediaAssets);
    }

    [Fact]
    public async Task UploadImage_StoresOriginalAndBoundedJpegThumbnail()
    {
        using var harness = new TestHarness();
        var ownerId = Guid.NewGuid();
        using var sourceImage = new Image<Rgba32>(600, 400);
        await using var encoded = new MemoryStream();
        await sourceImage.SaveAsPngAsync(encoded);

        var result = await harness.Service.UploadImageAsync(
            CreateFile("photo.png", encoded.ToArray()),
            ownerId);

        Assert.True(result.Success);
        Assert.Equal(600, result.Width);
        Assert.Equal(400, result.Height);
        Assert.Equal("image/png", result.MimeType);
        Assert.EndsWith("/thumbnail", result.ThumbnailUrl);
        var asset = Assert.Single(harness.DbContext.MediaAssets);
        Assert.Equal("image/jpeg", asset.ThumbnailContentType);

        await using var thumbnail = new MemoryStream();
        Assert.True(await harness.Storage.CopyToAsync(
            asset.ThumbnailStorageKey!,
            thumbnail,
            offset: 0,
            length: asset.ThumbnailSize!.Value));
        thumbnail.Position = 0;
        var thumbnailInfo = await Image.IdentifyAsync(thumbnail);
        Assert.Equal(300, thumbnailInfo.Width);
        Assert.Equal(200, thumbnailInfo.Height);
    }

    // F-01 / T1.2: a TIFF payload named .png must not reach the TIFF decoder.
    [Fact]
    public async Task UploadImage_RejectsTiffRenamedAsPng()
    {
        using var harness = new TestHarness();

        var result = await harness.Service.UploadImageAsync(
            CreateFile("photo.png", await EncodeImageAsync(".tiff")),
            Guid.NewGuid());

        Assert.False(result.Success);
        Assert.Equal(
            "Image content does not match a supported image format",
            result.Error);
        Assert.Empty(harness.DbContext.MediaAssets);
    }

    // F-01 / T1.2: the detected format must match the file extension.
    [Theory]
    [InlineData("photo.jpg", ".png")]
    [InlineData("photo.png", ".jpg")]
    [InlineData("photo.gif", ".bmp")]
    [InlineData("photo.webp", ".gif")]
    [InlineData("photo.bmp", ".webp")]
    public async Task UploadImage_RejectsContentThatDoesNotMatchExtension(
        string fileName,
        string actualFormat)
    {
        using var harness = new TestHarness();

        var result = await harness.Service.UploadImageAsync(
            CreateFile(fileName, await EncodeImageAsync(actualFormat)),
            Guid.NewGuid());

        Assert.False(result.Success);
        Assert.Equal(
            "Image content does not match a supported image format",
            result.Error);
        Assert.Empty(harness.DbContext.MediaAssets);
    }

    [Theory]
    [InlineData("photo.jpg", "image/jpeg")]
    [InlineData("photo.jpeg", "image/jpeg")]
    [InlineData("photo.PNG", "image/png")]
    [InlineData("photo.gif", "image/gif")]
    [InlineData("photo.webp", "image/webp")]
    [InlineData("photo.bmp", "image/bmp")]
    public async Task UploadImage_AcceptsEachAllowedFormatWithMatchingExtension(
        string fileName,
        string expectedMimeType)
    {
        using var harness = new TestHarness();

        var result = await harness.Service.UploadImageAsync(
            CreateFile(fileName, await EncodeImageAsync(Path.GetExtension(fileName))),
            Guid.NewGuid());

        Assert.True(result.Success, result.Error);
        Assert.Equal(expectedMimeType, result.MimeType);
        Assert.Single(harness.DbContext.MediaAssets);
    }

    private static async Task<byte[]> EncodeImageAsync(string format)
    {
        using var image = new Image<Rgba32>(16, 12);
        await using var encoded = new MemoryStream();
        switch (format.ToLowerInvariant())
        {
            case ".jpg":
            case ".jpeg":
                await image.SaveAsJpegAsync(encoded);
                break;
            case ".png":
                await image.SaveAsPngAsync(encoded);
                break;
            case ".gif":
                await image.SaveAsGifAsync(encoded);
                break;
            case ".webp":
                await image.SaveAsWebpAsync(encoded);
                break;
            case ".bmp":
                await image.SaveAsBmpAsync(encoded);
                break;
            case ".tiff":
                await image.SaveAsTiffAsync(encoded);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(format), format, null);
        }

        return encoded.ToArray();
    }

    [Theory]
    [InlineData("report.pdf")]
    [InlineData("archive.zip")]
    [InlineData("document.docx")]
    public async Task UploadFile_RejectsSpoofedDocumentContent(string fileName)
    {
        using var harness = new TestHarness();

        var result = await harness.Service.UploadFileAsync(
            CreateFile(fileName, "plain text with a misleading extension"),
            Guid.NewGuid());

        Assert.False(result.Success);
        Assert.Equal(
            "File content does not match the selected file type",
            result.Error);
        Assert.Empty(harness.DbContext.MediaAssets);
    }

    [Fact]
    public async Task DeleteAsset_RejectsAnotherUserAndAllowsOwner()
    {
        using var harness = new TestHarness();
        var ownerId = Guid.NewGuid();
        var upload = await harness.Service.UploadFileAsync(
            CreateFile("notes.txt", "private"),
            ownerId);
        Assert.True(upload.Success);
        var asset = Assert.Single(harness.DbContext.MediaAssets);

        var attackerResult = await harness.Service.DeleteAssetAsync(
            asset.Id,
            Guid.NewGuid());
        Assert.Equal(MediaAssetDeleteResult.NotFound, attackerResult);
        Assert.NotNull(await harness.Service.GetAssetAsync(asset.Id));

        var ownerResult = await harness.Service.DeleteAssetAsync(
            asset.Id,
            ownerId);
        Assert.Equal(MediaAssetDeleteResult.Deleted, ownerResult);
        Assert.Null(await harness.Service.GetAssetAsync(asset.Id));
        Assert.Empty(harness.DbContext.MediaAssets);
    }

    [Fact]
    public async Task DeleteAsset_HidesRecordBeforeFailedObjectCleanup()
    {
        using var harness = new TestHarness();
        var ownerId = Guid.NewGuid();
        var upload = await harness.Service.UploadFileAsync(
            CreateFile("notes.txt", "private"),
            ownerId);
        Assert.True(upload.Success);
        var assetId = Assert.Single(harness.DbContext.MediaAssets).Id;
        var failingService = harness.CreateService(
            new DeleteFailingStorage(harness.Storage));

        var result = await failingService.DeleteAssetAsync(assetId, ownerId);

        Assert.Equal(MediaAssetDeleteResult.StorageUnavailable, result);
        Assert.Null(await failingService.GetAssetAsync(assetId));
        var retained = Assert.Single(harness.DbContext.MediaAssets);
        Assert.NotNull(retained.DeletedAt);

        var retry = await harness.Service.DeleteAssetAsync(assetId, ownerId);
        Assert.Equal(MediaAssetDeleteResult.Deleted, retry);
        Assert.Empty(harness.DbContext.MediaAssets);
    }

    [Fact]
    public async Task UploadFile_ReportsStorageOutageAsRetryable()
    {
        using var harness = new TestHarness();
        var failingService = harness.CreateService(
            new StoreFailingStorage(harness.Storage));

        var result = await failingService.UploadFileAsync(
            CreateFile("notes.txt", "retry later"),
            Guid.NewGuid());

        Assert.False(result.Success);
        Assert.True(result.Retryable);
        Assert.Equal("Failed to upload file", result.Error);
        Assert.Empty(harness.DbContext.MediaAssets);
    }

    [Fact]
    public async Task UploadFile_RejectsDetectedContentBeforeStorage()
    {
        using var harness = new TestHarness();
        var scanner = new StubMalwareScanner(
            new MalwareScanResult(false, "Win.Test.EICAR_HDB-1"));
        var service = harness.CreateService(harness.Storage, scanner);

        var result = await service.UploadFileAsync(
            CreateFile("notes.txt", "detected payload"),
            Guid.NewGuid());

        Assert.False(result.Success);
        Assert.False(result.Retryable);
        Assert.Equal("Upload rejected by security scan", result.Error);
        Assert.Equal(
            Encoding.UTF8.GetBytes("detected payload"),
            scanner.LastScannedContent);
        Assert.Empty(harness.DbContext.MediaAssets);
        Assert.Empty(harness.StorageRootFiles);
    }

    [Fact]
    public async Task UploadImage_RejectsDetectedContentBeforeThumbnailStorage()
    {
        using var harness = new TestHarness();
        using var sourceImage = new Image<Rgba32>(8, 8);
        await using var encoded = new MemoryStream();
        await sourceImage.SaveAsPngAsync(encoded);
        var scanner = new StubMalwareScanner(
            new MalwareScanResult(false, "Img.Malware.Test"));
        var service = harness.CreateService(harness.Storage, scanner);

        var result = await service.UploadImageAsync(
            CreateFile("photo.png", encoded.ToArray()),
            Guid.NewGuid());

        Assert.False(result.Success);
        Assert.Equal("Upload rejected by security scan", result.Error);
        Assert.Empty(harness.DbContext.MediaAssets);
        Assert.Empty(harness.StorageRootFiles);
    }

    [Fact]
    public async Task UploadFile_ReportsScannerOutageAsRetryable()
    {
        using var harness = new TestHarness();
        var service = harness.CreateService(
            harness.Storage,
            new StubMalwareScanner(new IOException("scanner unavailable")));

        var result = await service.UploadFileAsync(
            CreateFile("notes.txt", "retry later"),
            Guid.NewGuid());

        Assert.False(result.Success);
        Assert.True(result.Retryable);
        Assert.Equal(
            "Security scan is temporarily unavailable",
            result.Error);
        Assert.Empty(harness.DbContext.MediaAssets);
        Assert.Empty(harness.StorageRootFiles);
    }

    [Fact]
    public async Task DeleteMedia_OwnerCanDeleteOwnLegacyFile()
    {
        using var harness = new TestHarness();
        var ownerId = Guid.NewGuid();
        var fileName = $"{ownerId}_{Guid.NewGuid()}.jpg";
        var filePath = Path.Combine(
            harness.Root,
            "media",
            "images",
            fileName);
        await File.WriteAllTextAsync(filePath, "owned");

        var deleted = await harness.Service.DeleteMediaAsync(
            $"images/{fileName}",
            ownerId);

        Assert.True(deleted);
        Assert.False(File.Exists(filePath));
    }

    [Fact]
    public async Task DeleteMedia_CannotDeleteAnotherUsersLegacyFile()
    {
        using var harness = new TestHarness();
        var ownerId = Guid.NewGuid();
        var attackerId = Guid.NewGuid();
        var fileName = $"{ownerId}_{Guid.NewGuid()}.jpg";
        var filePath = Path.Combine(
            harness.Root,
            "media",
            "images",
            fileName);
        await File.WriteAllTextAsync(filePath, "private");

        var deleted = await harness.Service.DeleteMediaAsync(
            $"images/{fileName}",
            attackerId);

        Assert.False(deleted);
        Assert.True(File.Exists(filePath));
    }

    [Fact]
    public async Task DeleteMedia_RejectsLegacyTraversal()
    {
        using var harness = new TestHarness();
        var requesterId = Guid.NewGuid();
        var victimId = Guid.NewGuid();
        var victimName = $"{victimId}_{Guid.NewGuid()}.pdf";
        var victimPath = Path.Combine(
            harness.Root,
            "media",
            "files",
            victimName);
        await File.WriteAllTextAsync(victimPath, "private");

        var deleted = await harness.Service.DeleteMediaAsync(
            $"images/{requesterId}_marker/../../files/{victimName}",
            requesterId);

        Assert.False(deleted);
        Assert.True(File.Exists(victimPath));
    }

    [Fact]
    public async Task DeleteMedia_OwnerCanDeleteGeneratedLegacyThumbnail()
    {
        using var harness = new TestHarness();
        var ownerId = Guid.NewGuid();
        var fileName = $"thumb_{ownerId}_{Guid.NewGuid()}.jpg";
        var filePath = Path.Combine(
            harness.Root,
            "media",
            "thumbnails",
            fileName);
        await File.WriteAllTextAsync(filePath, "thumbnail");

        var deleted = await harness.Service.DeleteMediaAsync(
            $"thumbnails/{fileName}",
            ownerId);

        Assert.True(deleted);
        Assert.False(File.Exists(filePath));
    }

    private static IFormFile CreateFile(string fileName, string content)
        => CreateFile(fileName, Encoding.UTF8.GetBytes(content));

    private static IFormFile CreateFile(string fileName, byte[] content)
    {
        var stream = new MemoryStream(content);
        return new FormFile(
            stream,
            baseStreamOffset: 0,
            length: content.Length,
            name: "file",
            fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = "application/octet-stream",
        };
    }

    private static byte[] ValidContentFor(string fileName)
        => Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".txt" => Encoding.UTF8.GetBytes("durable media"),
            ".pdf" => Encoding.ASCII.GetBytes(
                "%PDF-1.7\n1 0 obj\n<<>>\nendobj\n%%EOF"),
            ".zip" => CreateZip(("content.txt", "durable media")),
            _ => throw new ArgumentOutOfRangeException(nameof(fileName)),
        };

    private static byte[] CreateZip(params (string Name, string Content)[] files)
    {
        using var output = new MemoryStream();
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

        return output.ToArray();
    }

    private sealed class TestHarness : IDisposable
    {
        private readonly StubWebHostEnvironment _environment;
        private readonly IConfiguration _configuration;

        public string Root { get; }
        public MessagingDbContext DbContext { get; }
        public FileSystemMediaObjectStorage Storage { get; }
        public MediaService Service { get; }
        public IEnumerable<string> StorageRootFiles
            => Directory.Exists(Path.Combine(Root, "objects"))
                ? Directory.EnumerateFiles(
                    Path.Combine(Root, "objects"),
                    "*",
                    SearchOption.AllDirectories)
                : [];

        public TestHarness(string? publicBaseUrl = null)
        {
            Root = Path.Combine(
                Path.GetTempPath(),
                "media-tests-" + Guid.NewGuid());
            Directory.CreateDirectory(Root);
            foreach (var directory in new[]
                     {
                         "images",
                         "thumbnails",
                         "videos",
                         "audio",
                         "files",
                     })
            {
                Directory.CreateDirectory(
                    Path.Combine(Root, "media", directory));
            }

            _environment = new StubWebHostEnvironment(Root);
            var settings = Options.Create(new MediaStorageSettings
            {
                Provider = MediaStorageSettings.FileSystemProvider,
                FileSystemRoot = "objects",
            });
            Storage = new FileSystemMediaObjectStorage(settings, _environment);

            var dbOptions = new DbContextOptionsBuilder<MessagingDbContext>()
                .UseInMemoryDatabase("media-tests-" + Guid.NewGuid())
                .Options;
            DbContext = new MessagingDbContext(dbOptions);

            var values = publicBaseUrl == null
                ? null
                : new Dictionary<string, string?>
                {
                    ["Deployment:PublicBaseUrl"] = publicBaseUrl,
                };
            _configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(values)
                .Build();
            Service = CreateService(
                Storage,
                new StubMalwareScanner(MalwareScanResult.Clean));
        }

        public MediaService CreateService(
            IMediaObjectStorage storage,
            IMalwareScanner? malwareScanner = null)
            => new(
                _environment,
                NullLogger<MediaService>.Instance,
                _configuration,
                storage,
                malwareScanner
                    ?? new StubMalwareScanner(MalwareScanResult.Clean),
                DbContext);

        public void Dispose()
        {
            DbContext.Dispose();
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }
    }

    private sealed class StubMalwareScanner : IMalwareScanner
    {
        private readonly MalwareScanResult? _result;
        private readonly Exception? _exception;

        public byte[]? LastScannedContent { get; private set; }

        public StubMalwareScanner(MalwareScanResult result)
        {
            _result = result;
        }

        public StubMalwareScanner(Exception exception)
        {
            _exception = exception;
        }

        public async Task<MalwareScanResult> ScanAsync(
            Stream content,
            CancellationToken cancellationToken = default)
        {
            if (_exception != null)
            {
                throw _exception;
            }

            await using var copy = new MemoryStream();
            await content.CopyToAsync(copy, cancellationToken);
            LastScannedContent = copy.ToArray();
            return _result!;
        }

        public Task CheckHealthAsync(
            CancellationToken cancellationToken = default)
            => _exception == null
                ? Task.CompletedTask
                : Task.FromException(_exception);
    }

    private sealed class DeleteFailingStorage : IMediaObjectStorage
    {
        private readonly IMediaObjectStorage _inner;

        public DeleteFailingStorage(IMediaObjectStorage inner)
        {
            _inner = inner;
        }

        public Task StoreAsync(
            string key,
            Stream content,
            long contentLength,
            string contentType,
            CancellationToken cancellationToken = default)
            => _inner.StoreAsync(
                key,
                content,
                contentLength,
                contentType,
                cancellationToken);

        public Task<bool> CopyToAsync(
            string key,
            Stream destination,
            long offset,
            long length,
            CancellationToken cancellationToken = default)
            => _inner.CopyToAsync(
                key,
                destination,
                offset,
                length,
                cancellationToken);

        public Task DeleteAsync(
            string key,
            CancellationToken cancellationToken = default)
            => throw new IOException("simulated storage outage");

        public Task CheckHealthAsync(
            CancellationToken cancellationToken = default)
            => _inner.CheckHealthAsync(cancellationToken);
    }

    private sealed class StoreFailingStorage : IMediaObjectStorage
    {
        private readonly IMediaObjectStorage _inner;

        public StoreFailingStorage(IMediaObjectStorage inner)
        {
            _inner = inner;
        }

        public Task StoreAsync(
            string key,
            Stream content,
            long contentLength,
            string contentType,
            CancellationToken cancellationToken = default)
            => throw new IOException("simulated storage outage");

        public Task<bool> CopyToAsync(
            string key,
            Stream destination,
            long offset,
            long length,
            CancellationToken cancellationToken = default)
            => _inner.CopyToAsync(
                key,
                destination,
                offset,
                length,
                cancellationToken);

        public Task DeleteAsync(
            string key,
            CancellationToken cancellationToken = default)
            => _inner.DeleteAsync(key, cancellationToken);

        public Task CheckHealthAsync(
            CancellationToken cancellationToken = default)
            => _inner.CheckHealthAsync(cancellationToken);
    }

    private sealed class StubWebHostEnvironment : IWebHostEnvironment
    {
        public string WebRootPath { get; set; }
        public IFileProvider WebRootFileProvider { get; set; } =
            new NullFileProvider();
        public string ApplicationName { get; set; } = "MessagingApp.Tests";
        public IFileProvider ContentRootFileProvider { get; set; } =
            new NullFileProvider();
        public string ContentRootPath { get; set; }
        public string EnvironmentName { get; set; } = "Development";

        public StubWebHostEnvironment(string root)
        {
            WebRootPath = root;
            ContentRootPath = root;
        }
    }
}
