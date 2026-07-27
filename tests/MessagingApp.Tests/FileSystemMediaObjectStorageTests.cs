using System.Text;
using MessagingApp.Api.Configuration;
using MessagingApp.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Xunit;

namespace MessagingApp.Tests;

public class FileSystemMediaObjectStorageTests
{
    [Fact]
    public async Task CopyToAsync_ReturnsOnlyRequestedRange()
    {
        using var harness = new StorageHarness();
        var content = Encoding.ASCII.GetBytes("0123456789");
        await using var source = new MemoryStream(content);
        await harness.Storage.StoreAsync(
            "assets/owner/asset/original.txt",
            source,
            content.Length,
            "text/plain");
        await using var destination = new MemoryStream();

        var found = await harness.Storage.CopyToAsync(
            "assets/owner/asset/original.txt",
            destination,
            offset: 3,
            length: 4);

        Assert.True(found);
        Assert.Equal("3456", Encoding.ASCII.GetString(destination.ToArray()));
    }

    [Theory]
    [InlineData("../outside")]
    [InlineData("/absolute")]
    [InlineData("assets\\outside")]
    [InlineData("assets//outside")]
    public async Task StoreAsync_RejectsUnsafeKeys(string key)
    {
        using var harness = new StorageHarness();
        await using var source = new MemoryStream([1, 2, 3]);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            harness.Storage.StoreAsync(
                key,
                source,
                source.Length,
                "application/octet-stream"));
    }

    private sealed class StorageHarness : IDisposable
    {
        private readonly string _root;
        public FileSystemMediaObjectStorage Storage { get; }

        public StorageHarness()
        {
            _root = Path.Combine(
                Path.GetTempPath(),
                "storage-tests-" + Guid.NewGuid());
            Directory.CreateDirectory(_root);
            var environment = new StubEnvironment(_root);
            Storage = new FileSystemMediaObjectStorage(
                Options.Create(new MediaStorageSettings
                {
                    FileSystemRoot = "objects",
                }),
                environment);
        }

        public void Dispose()
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
    }

    private sealed class StubEnvironment : IWebHostEnvironment
    {
        public string WebRootPath { get; set; }
        public IFileProvider WebRootFileProvider { get; set; } =
            new NullFileProvider();
        public string ApplicationName { get; set; } = "MessagingApp.Tests";
        public IFileProvider ContentRootFileProvider { get; set; } =
            new NullFileProvider();
        public string ContentRootPath { get; set; }
        public string EnvironmentName { get; set; } = "Development";

        public StubEnvironment(string root)
        {
            WebRootPath = root;
            ContentRootPath = root;
        }
    }
}
