using MessagingApp.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace MessagingApp.Tests;

public class MediaServiceTests
{
    private sealed class StubWebHostEnvironment : IWebHostEnvironment
    {
        public string WebRootPath { get; set; }
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "MessagingApp.Tests";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; }
        public string EnvironmentName { get; set; } = "Development";

        public StubWebHostEnvironment(string root)
        {
            WebRootPath = root;
            ContentRootPath = root;
        }
    }

    private static MediaService CreateService()
        => CreateService(out _);

    private static MediaService CreateService(out string root, string? publicBaseUrl = null)
    {
        root = Path.Combine(Path.GetTempPath(), "media-tests-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        var env = new StubWebHostEnvironment(root);
        var values = publicBaseUrl == null
            ? null
            : new Dictionary<string, string?>
            {
                ["Deployment:PublicBaseUrl"] = publicBaseUrl,
            };
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();
        return new MediaService(env, NullLogger<MediaService>.Instance, config);
    }

    private static IFormFile FakeFile(string fileName, long length = 16)
    {
        var mock = new Mock<IFormFile>();
        mock.SetupGet(f => f.FileName).Returns(fileName);
        mock.SetupGet(f => f.Length).Returns(length);
        mock.Setup(f => f.CopyToAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        return mock.Object;
    }

    [Theory]
    [InlineData("malware.exe")]
    [InlineData("page.html")]
    [InlineData("icon.svg")]
    [InlineData("noextension")]
    public async Task UploadFile_RejectsDisallowedExtensions(string fileName)
    {
        var service = CreateService();

        var result = await service.UploadFileAsync(FakeFile(fileName), Guid.NewGuid());

        Assert.False(result.Success);
        Assert.Equal("File type not allowed", result.Error);
    }

    [Theory]
    [InlineData("notes.txt")]
    [InlineData("report.pdf")]
    [InlineData("archive.zip")]
    public async Task UploadFile_AllowsWhitelistedExtensions(string fileName)
    {
        var service = CreateService();

        var result = await service.UploadFileAsync(FakeFile(fileName), Guid.NewGuid());

        Assert.True(result.Success);
    }

    [Fact]
    public async Task DeleteMedia_OwnerCanDeleteOwnFile()
    {
        var service = CreateService(out var root);
        var ownerId = Guid.NewGuid();
        var fileName = $"{ownerId}_{Guid.NewGuid()}.jpg";
        var filePath = Path.Combine(root, "media", "images", fileName);
        await File.WriteAllTextAsync(filePath, "owned");

        var deleted = await service.DeleteMediaAsync($"images/{fileName}", ownerId);

        Assert.True(deleted);
        Assert.False(File.Exists(filePath));
    }

    [Fact]
    public async Task DeleteMedia_CannotDeleteAnotherUsersFile()
    {
        var service = CreateService(out var root);
        var ownerId = Guid.NewGuid();
        var attackerId = Guid.NewGuid();
        var fileName = $"{ownerId}_{Guid.NewGuid()}.jpg";
        var filePath = Path.Combine(root, "media", "images", fileName);
        await File.WriteAllTextAsync(filePath, "private");

        var deleted = await service.DeleteMediaAsync($"images/{fileName}", attackerId);

        Assert.False(deleted);
        Assert.True(File.Exists(filePath));
    }

    [Fact]
    public async Task DeleteMedia_RejectsTraversalEvenWhenPathContainsRequesterId()
    {
        var service = CreateService(out var root);
        var requesterId = Guid.NewGuid();
        var victimId = Guid.NewGuid();
        var victimName = $"{victimId}_{Guid.NewGuid()}.pdf";
        var victimPath = Path.Combine(root, "media", "files", victimName);
        await File.WriteAllTextAsync(victimPath, "private");

        var deleted = await service.DeleteMediaAsync(
            $"images/{requesterId}_marker/../../files/{victimName}",
            requesterId);

        Assert.False(deleted);
        Assert.True(File.Exists(victimPath));
    }

    [Fact]
    public async Task DeleteMedia_OwnerCanDeleteGeneratedThumbnail()
    {
        var service = CreateService(out var root);
        var ownerId = Guid.NewGuid();
        var fileName = $"thumb_{ownerId}_{Guid.NewGuid()}.jpg";
        var filePath = Path.Combine(root, "media", "thumbnails", fileName);
        await File.WriteAllTextAsync(filePath, "thumbnail");

        var deleted = await service.DeleteMediaAsync($"thumbnails/{fileName}", ownerId);

        Assert.True(deleted);
        Assert.False(File.Exists(filePath));
    }

    [Fact]
    public async Task UploadFile_UsesConfiguredPublicBaseUrl()
    {
        var service = CreateService(out _, "https://api.example.test/");
        var file = FakeFile("notes.txt");

        var result = await service.UploadFileAsync(file, Guid.NewGuid());

        Assert.True(result.Success);
        Assert.StartsWith("https://api.example.test/media/files/", result.MediaUrl);
    }
}
