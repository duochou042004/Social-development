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
    {
        var root = Path.Combine(Path.GetTempPath(), "media-tests-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        var env = new StubWebHostEnvironment(root);
        var config = new ConfigurationBuilder().Build();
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
}
