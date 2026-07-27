using System.Net;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using MessagingApp.Api.Configuration;
using Microsoft.Extensions.Options;

namespace MessagingApp.Api.Services;

public interface IMediaObjectStorage
{
    Task StoreAsync(
        string key,
        Stream content,
        long contentLength,
        string contentType,
        CancellationToken cancellationToken = default);

    Task<bool> CopyToAsync(
        string key,
        Stream destination,
        long offset,
        long length,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(string key, CancellationToken cancellationToken = default);
    Task CheckHealthAsync(CancellationToken cancellationToken = default);
}

public sealed class FileSystemMediaObjectStorage : IMediaObjectStorage
{
    private readonly string _root;

    public FileSystemMediaObjectStorage(
        IOptions<MediaStorageSettings> options,
        IWebHostEnvironment environment)
    {
        var configuredRoot = options.Value.FileSystemRoot;
        _root = Path.GetFullPath(
            Path.IsPathRooted(configuredRoot)
                ? configuredRoot
                : Path.Combine(environment.ContentRootPath, configuredRoot));
        Directory.CreateDirectory(_root);
    }

    public async Task StoreAsync(
        string key,
        Stream content,
        long contentLength,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        if (contentLength < 0
            || (content.CanSeek
                && content.Length - content.Position != contentLength))
        {
            throw new ArgumentException(
                "Media object length does not match the readable stream length.",
                nameof(contentLength));
        }

        var destination = ResolveKey(key);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);

        var temporaryPath = destination + $".upload-{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var output = new FileStream(
                             temporaryPath,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None,
                             bufferSize: 81920,
                             FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                await content.CopyToAsync(output, cancellationToken);
                await output.FlushAsync(cancellationToken);
            }

            var actualLength = new FileInfo(temporaryPath).Length;
            if (actualLength != contentLength)
            {
                throw new InvalidDataException(
                    $"Media object length mismatch: expected {contentLength}, wrote {actualLength}.");
            }

            File.Move(temporaryPath, destination, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    public async Task<bool> CopyToAsync(
        string key,
        Stream destination,
        long offset,
        long length,
        CancellationToken cancellationToken = default)
    {
        var sourcePath = ResolveKey(key);
        if (!File.Exists(sourcePath))
        {
            return false;
        }

        await using var source = new FileStream(
            sourcePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        if (offset < 0 || length < 0 || offset > source.Length - length)
        {
            return false;
        }

        source.Position = offset;
        await CopyExactlyAsync(source, destination, length, cancellationToken);
        return true;
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        var path = ResolveKey(key);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    public async Task CheckHealthAsync(
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(_root);
        var probePath = Path.Combine(
            _root,
            $".health-{Guid.NewGuid():N}.tmp");
        try
        {
            await using var probe = new FileStream(
                probePath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 1,
                FileOptions.Asynchronous);
            await probe.WriteAsync(
                new byte[] { 0 },
                cancellationToken);
            await probe.FlushAsync(cancellationToken);
        }
        finally
        {
            if (File.Exists(probePath))
            {
                File.Delete(probePath);
            }
        }
    }

    private string ResolveKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key)
            || Path.IsPathRooted(key)
            || key.Contains('\\', StringComparison.Ordinal))
        {
            throw new ArgumentException("Media storage key is invalid.", nameof(key));
        }

        var segments = key.Split('/');
        if (segments.Any(segment =>
                string.IsNullOrWhiteSpace(segment)
                || segment is "." or ".."
                || Path.GetFileName(segment) != segment))
        {
            throw new ArgumentException("Media storage key is invalid.", nameof(key));
        }

        var resolved = Path.GetFullPath(Path.Combine(_root, Path.Combine(segments)));
        var rootPrefix = _root.TrimEnd(Path.DirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        var pathComparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        if (!resolved.StartsWith(rootPrefix, pathComparison))
        {
            throw new ArgumentException("Media storage key escapes its configured root.", nameof(key));
        }

        return resolved;
    }

    internal static async Task CopyExactlyAsync(
        Stream source,
        Stream destination,
        long length,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[81920];
        var remaining = length;
        while (remaining > 0)
        {
            var count = (int)Math.Min(buffer.Length, remaining);
            var read = await source.ReadAsync(
                buffer.AsMemory(0, count),
                cancellationToken);
            if (read == 0)
            {
                throw new EndOfStreamException("Media object ended before the requested range.");
            }

            await destination.WriteAsync(
                buffer.AsMemory(0, read),
                cancellationToken);
            remaining -= read;
        }
    }
}

public sealed class S3MediaObjectStorage : IMediaObjectStorage
{
    private readonly IAmazonS3 _client;
    private readonly MediaStorageSettings _settings;
    private readonly SemaphoreSlim _initializationLock = new(1, 1);
    private volatile bool _initialized;

    public S3MediaObjectStorage(
        IAmazonS3 client,
        IOptions<MediaStorageSettings> options)
    {
        _client = client;
        _settings = options.Value;
    }

    public async Task StoreAsync(
        string key,
        Stream content,
        long contentLength,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        if (contentLength < 0
            || (content.CanSeek
                && content.Length - content.Position != contentLength))
        {
            throw new ArgumentException(
                "Media object length does not match the readable stream length.",
                nameof(contentLength));
        }

        await EnsureBucketAsync(cancellationToken);
        await _client.PutObjectAsync(
            new PutObjectRequest
            {
                BucketName = _settings.BucketName,
                Key = key,
                InputStream = content,
                AutoCloseStream = false,
                AutoResetStreamPosition = false,
                ContentType = contentType,
            },
            cancellationToken);
    }

    public async Task<bool> CopyToAsync(
        string key,
        Stream destination,
        long offset,
        long length,
        CancellationToken cancellationToken = default)
    {
        if (offset < 0
            || length <= 0
            || offset > long.MaxValue - length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(length),
                "S3 media ranges must contain at least one byte and must not overflow.");
        }

        await EnsureBucketAsync(cancellationToken);
        try
        {
            using var response = await _client.GetObjectAsync(
                new GetObjectRequest
                {
                    BucketName = _settings.BucketName,
                    Key = key,
                    ByteRange = new ByteRange(offset, offset + length - 1),
                },
                cancellationToken);
            await FileSystemMediaObjectStorage.CopyExactlyAsync(
                response.ResponseStream,
                destination,
                length,
                cancellationToken);
            return true;
        }
        catch (AmazonS3Exception exception)
            when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public async Task DeleteAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        await EnsureBucketAsync(cancellationToken);
        await _client.DeleteObjectAsync(
            new DeleteObjectRequest
            {
                BucketName = _settings.BucketName,
                Key = key,
            },
            cancellationToken);
    }

    public async Task CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        if (!_initialized)
        {
            await EnsureBucketAsync(cancellationToken);
            return;
        }

        if (!await BucketExistsAsync(cancellationToken))
        {
            throw new InvalidOperationException(
                $"Media storage bucket '{_settings.BucketName}' does not exist.");
        }
    }

    private async Task EnsureBucketAsync(CancellationToken cancellationToken)
    {
        if (_initialized)
        {
            return;
        }

        await _initializationLock.WaitAsync(cancellationToken);
        try
        {
            if (_initialized)
            {
                return;
            }

            var exists = await BucketExistsAsync(cancellationToken);
            if (!exists)
            {
                if (!_settings.AutoCreateBucket)
                {
                    throw new InvalidOperationException(
                        $"Media storage bucket '{_settings.BucketName}' does not exist.");
                }

                await _client.PutBucketAsync(
                    new PutBucketRequest
                    {
                        BucketName = _settings.BucketName,
                    },
                    cancellationToken);
            }

            _initialized = true;
        }
        finally
        {
            _initializationLock.Release();
        }
    }

    private async Task<bool> BucketExistsAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            await _client.HeadBucketAsync(
                new HeadBucketRequest
                {
                    BucketName = _settings.BucketName,
                },
                cancellationToken);
            return true;
        }
        catch (AmazonS3Exception exception)
            when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }
}

public static class MediaStorageRegistration
{
    public static IAmazonS3 CreateS3Client(MediaStorageSettings settings)
    {
        var config = new AmazonS3Config
        {
            ForcePathStyle = settings.ForcePathStyle,
        };

        if (!string.IsNullOrWhiteSpace(settings.ServiceUrl))
        {
            config.ServiceURL = settings.ServiceUrl.Trim().TrimEnd('/');
            config.AuthenticationRegion = settings.Region;
        }
        else
        {
            config.RegionEndpoint = RegionEndpoint.GetBySystemName(settings.Region);
        }

        if (!string.IsNullOrWhiteSpace(settings.AccessKey))
        {
            return new AmazonS3Client(
                new BasicAWSCredentials(settings.AccessKey, settings.SecretKey),
                config);
        }

        return new AmazonS3Client(config);
    }
}
