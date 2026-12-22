using System.Security.Cryptography;
using MessagingApp.Api.Data;
using MessagingApp.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;

namespace MessagingApp.Tests.Integration;

// Boots the real API pipeline in-memory (routing, model binding, FluentValidation,
// auth, cookies, exception handling) with external dependencies replaced by
// test doubles: in-memory EF, an in-memory distributed cache, and a fake email
// sender. The "Testing" environment skips DB migration / Mongo index init and
// rate limiting.
public class ApiWebApplicationFactory : WebApplicationFactory<Program>
{
    public readonly FakeEmailSender Email = new();

    // Sees the registrations of Program.cs before the test doubles replace them.
    public Action<IServiceCollection>? BeforeTestDoubles { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var vapid = GenerateVapidKeys();
        builder.UseEnvironment("Testing");
        builder.UseSetting("WebPush:Subject", "mailto:tests@example.test");
        builder.UseSetting("WebPush:PublicKey", vapid.PublicKey);
        builder.UseSetting("WebPush:PrivateKey", vapid.PrivateKey);

        builder.ConfigureTestServices(services =>
        {
            BeforeTestDoubles?.Invoke(services);

            // Remove every EF registration tied to MessagingDbContext (options, the
            // EF8 options-configuration, and the context) to avoid provider clashes.
            var efDescriptors = services.Where(d =>
                d.ServiceType == typeof(MessagingDbContext) ||
                d.ServiceType == typeof(DbContextOptions) ||
                (d.ServiceType.IsGenericType &&
                 d.ServiceType.GetGenericArguments().Contains(typeof(MessagingDbContext))))
                .ToList();
            foreach (var d in efDescriptors) services.Remove(d);

            services.AddDbContext<MessagingDbContext>(o => o.UseInMemoryDatabase("integration-tests"));

            // Keep media integration tests fully in-process while exercising the
            // same storage boundary used by filesystem and S3 implementations.
            RemoveAll<IMediaObjectStorage>(services);
            services.AddSingleton<IMediaObjectStorage, InMemoryMediaObjectStorage>();

            // Single in-memory distributed cache (OTP store) shared across the app.
            RemoveAll<IDistributedCache>(services);
            services.AddDistributedMemoryCache();
            RemoveAll<IAttemptCounter>(services);
            services.AddSingleton<IAttemptCounter, InMemoryAttemptCounter>();

            // Fake email sender that captures OTPs.
            RemoveAll<IEmailSender>(services);
            services.AddSingleton<IEmailSender>(Email);
        });
    }

    private static (string PublicKey, string PrivateKey) GenerateVapidKeys()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var parameters = key.ExportParameters(includePrivateParameters: true);
        var publicKey = new byte[65];
        publicKey[0] = 4;
        parameters.Q.X!.CopyTo(publicKey, 1);
        parameters.Q.Y!.CopyTo(publicKey, 33);
        return (
            ToBase64Url(publicKey),
            ToBase64Url(parameters.D!));
    }

    private static string ToBase64Url(byte[] value)
        => Convert.ToBase64String(value)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private sealed class InMemoryMediaObjectStorage : IMediaObjectStorage
    {
        private readonly Dictionary<string, byte[]> _objects = new(
            StringComparer.Ordinal);
        private readonly object _sync = new();

        public async Task StoreAsync(
            string key,
            Stream content,
            long contentLength,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            await using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, cancellationToken);
            var bytes = buffer.ToArray();
            if (bytes.LongLength != contentLength)
            {
                throw new InvalidDataException("Unexpected test object length.");
            }

            lock (_sync)
            {
                _objects[key] = bytes;
            }
        }

        public async Task<bool> CopyToAsync(
            string key,
            Stream destination,
            long offset,
            long length,
            CancellationToken cancellationToken = default)
        {
            byte[]? bytes;
            lock (_sync)
            {
                _objects.TryGetValue(key, out bytes);
            }

            if (bytes == null
                || offset < 0
                || length < 0
                || offset > bytes.LongLength - length)
            {
                return false;
            }

            await destination.WriteAsync(
                bytes.AsMemory((int)offset, (int)length),
                cancellationToken);
            return true;
        }

        public Task DeleteAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                _objects.Remove(key);
            }

            return Task.CompletedTask;
        }

        public Task CheckHealthAsync(
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private static void RemoveAll<T>(IServiceCollection services)
    {
        foreach (var d in services.Where(d => d.ServiceType == typeof(T)).ToList())
            services.Remove(d);
    }
}
