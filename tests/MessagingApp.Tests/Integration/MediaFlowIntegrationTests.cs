using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using MessagingApp.Api.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace MessagingApp.Tests.Integration;

[Collection(IntegrationCollection.Name)]
public class MediaFlowIntegrationTests
{
    private readonly ApiWebApplicationFactory _factory;

    public MediaFlowIntegrationTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Upload_RangeRead_AndOwnerDelete_UseStableAssetRoute()
    {
        var authenticatedClient = Client();
        var accessToken = await RegisterAsync(authenticatedClient);
        authenticatedClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

        var payload = Encoding.UTF8.GetBytes("durable media");
        using var form = new MultipartFormDataContent();
        using var file = new ByteArrayContent(payload);
        file.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        form.Add(file, "file", "notes.txt");

        var upload = await authenticatedClient.PostAsync(
            "/api/media/upload-file",
            form);
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        using var uploadDocument = JsonDocument.Parse(
            await upload.Content.ReadAsStringAsync());
        var mediaUrl = uploadDocument.RootElement
            .GetProperty("mediaUrl")
            .GetString();
        Assert.NotNull(mediaUrl);
        var assetPath = new Uri(mediaUrl!).PathAndQuery;
        Assert.Matches(
            "^/api/media/assets/[0-9a-f-]{36}$",
            assetPath);

        using var anonymousClient = Client();
        using var rangeRequest = new HttpRequestMessage(
            HttpMethod.Get,
            assetPath);
        rangeRequest.Headers.Range = new RangeHeaderValue(2, 5);
        var rangeResponse = await anonymousClient.SendAsync(rangeRequest);
        Assert.Equal(HttpStatusCode.PartialContent, rangeResponse.StatusCode);
        Assert.Equal(
            "rabl",
            await rangeResponse.Content.ReadAsStringAsync());
        Assert.Equal(
            "bytes 2-5/13",
            rangeResponse.Content.Headers.ContentRange?.ToString());
        Assert.Equal(
            "attachment",
            rangeResponse.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Contains(
            "private",
            rangeResponse.Headers.CacheControl?.ToString());

        using var suffixRequest = new HttpRequestMessage(
            HttpMethod.Get,
            assetPath);
        suffixRequest.Headers.Range = new RangeHeaderValue(
            from: null,
            to: 4);
        var suffixResponse = await anonymousClient.SendAsync(suffixRequest);
        Assert.Equal(HttpStatusCode.PartialContent, suffixResponse.StatusCode);
        Assert.Equal("edia", await suffixResponse.Content.ReadAsStringAsync());

        using var invalidRangeRequest = new HttpRequestMessage(
            HttpMethod.Get,
            assetPath);
        invalidRangeRequest.Headers.Range = new RangeHeaderValue(99, 100);
        var invalidRangeResponse = await anonymousClient.SendAsync(
            invalidRangeRequest);
        Assert.Equal(
            HttpStatusCode.RequestedRangeNotSatisfiable,
            invalidRangeResponse.StatusCode);
        Assert.Equal(
            "bytes */13",
            invalidRangeResponse.Content.Headers.ContentRange?.ToString());

        using var headRequest = new HttpRequestMessage(HttpMethod.Head, assetPath);
        var headResponse = await anonymousClient.SendAsync(headRequest);
        Assert.Equal(HttpStatusCode.OK, headResponse.StatusCode);
        Assert.Equal(payload.LongLength, headResponse.Content.Headers.ContentLength);
        Assert.Empty(await headResponse.Content.ReadAsByteArrayAsync());

        var delete = await authenticatedClient.DeleteAsync(assetPath);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await anonymousClient.GetAsync(assetPath)).StatusCode);
    }

    [Fact]
    public async Task Upload_ReturnsRetryableServiceUnavailableWhenScannerIsDown()
    {
        using var scannerFactory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                foreach (var descriptor in services
                             .Where(descriptor =>
                                 descriptor.ServiceType
                                 == typeof(IMalwareScanner))
                             .ToList())
                {
                    services.Remove(descriptor);
                }

                services.AddSingleton<IMalwareScanner>(
                    new UnavailableMalwareScanner());
            }));
        using var authenticatedClient = scannerFactory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                HandleCookies = true,
            });
        var accessToken = await RegisterAsync(authenticatedClient);
        authenticatedClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

        using var form = new MultipartFormDataContent();
        using var file = new ByteArrayContent(
            Encoding.UTF8.GetBytes("scan me"));
        file.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        form.Add(file, "file", "notes.txt");

        var response = await authenticatedClient.PostAsync(
            "/api/media/upload-file",
            form);

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            response.StatusCode);
        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());
        Assert.True(document.RootElement.GetProperty("retryable").GetBoolean());
        Assert.Equal(
            "Security scan is temporarily unavailable",
            document.RootElement.GetProperty("error").GetString());

        await using var avatarBytes = new MemoryStream();
        using (var image = new Image<Rgba32>(8, 8))
        {
            await image.SaveAsPngAsync(avatarBytes);
        }

        using var avatarForm = new MultipartFormDataContent();
        using var avatarFile = new ByteArrayContent(avatarBytes.ToArray());
        avatarFile.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        avatarForm.Add(avatarFile, "file", "avatar.png");

        var avatarResponse = await authenticatedClient.PostAsync(
            "/api/users/avatar",
            avatarForm);
        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            avatarResponse.StatusCode);
        using var avatarDocument = JsonDocument.Parse(
            await avatarResponse.Content.ReadAsStringAsync());
        Assert.True(
            avatarDocument.RootElement
                .GetProperty("retryable")
                .GetBoolean());
    }

    [Fact]
    public async Task AvatarUpload_UsesStableAssetsAndCleansUpPreviousAsset()
    {
        using var authenticatedClient = Client();
        var accessToken = await RegisterAsync(authenticatedClient);
        authenticatedClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

        using (var spoofedForm = new MultipartFormDataContent())
        using (var spoofedFile = new ByteArrayContent(
                   Encoding.UTF8.GetBytes("not an image")))
        {
            spoofedFile.Headers.ContentType =
                new MediaTypeHeaderValue("image/png");
            spoofedForm.Add(spoofedFile, "file", "avatar.png");
            var spoofedResponse = await authenticatedClient.PostAsync(
                "/api/users/avatar",
                spoofedForm);
            Assert.Equal(HttpStatusCode.BadRequest, spoofedResponse.StatusCode);
        }

        var firstAvatar = await UploadAvatarAsync(authenticatedClient);
        var secondAvatar = await UploadAvatarAsync(authenticatedClient);
        Assert.NotEqual(firstAvatar, secondAvatar);
        Assert.Matches(
            "^/api/media/assets/[0-9a-f-]{36}$",
            new Uri(secondAvatar).AbsolutePath);

        using var anonymousClient = Client();
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await anonymousClient.GetAsync(firstAvatar)).StatusCode);
        var currentAvatar = await anonymousClient.GetAsync(secondAvatar);
        Assert.Equal(HttpStatusCode.OK, currentAvatar.StatusCode);
        Assert.Equal(
            "image/png",
            currentAvatar.Content.Headers.ContentType?.MediaType);
    }

    private HttpClient Client()
        => _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = true,
        });

    private async Task<string> RegisterAsync(HttpClient client)
    {
        var email = $"media-{Guid.NewGuid():N}@example.com";
        var send = await client.PostAsJsonAsync(
            "/api/auth/send-otp",
            new { email });
        Assert.Equal(HttpStatusCode.OK, send.StatusCode);
        var otp = _factory.Email.LastOtpFor(email);
        Assert.NotNull(otp);

        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                otp,
                displayName = "Media User",
            });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        using var document = JsonDocument.Parse(
            await register.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("accessToken").GetString()!;
    }

    private static async Task<string> UploadAvatarAsync(HttpClient client)
    {
        await using var bytes = new MemoryStream();
        using (var image = new Image<Rgba32>(8, 8))
        {
            await image.SaveAsPngAsync(bytes);
        }

        using var form = new MultipartFormDataContent();
        using var file = new ByteArrayContent(bytes.ToArray());
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(file, "file", "avatar.png");
        var response = await client.PostAsync("/api/users/avatar", form);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("avatarUrl").GetString()!;
    }

    private sealed class UnavailableMalwareScanner : IMalwareScanner
    {
        public Task<MalwareScanResult> ScanAsync(
            Stream content,
            CancellationToken cancellationToken = default)
            => Task.FromException<MalwareScanResult>(
                new IOException("simulated scanner outage"));

        public Task CheckHealthAsync(
            CancellationToken cancellationToken = default)
            => Task.FromException(
                new IOException("simulated scanner outage"));
    }
}
