using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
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
}
