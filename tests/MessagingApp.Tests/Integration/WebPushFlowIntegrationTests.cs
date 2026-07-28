using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MessagingApp.Tests.Integration;

[Collection(IntegrationCollection.Name)]
public class WebPushFlowIntegrationTests
{
    private readonly ApiWebApplicationFactory _factory;

    public WebPushFlowIntegrationTests(ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task AuthenticatedUser_CanManageARealWebPushSubscription()
    {
        using var ownerClient = _factory.CreateClient();
        ownerClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                await RegisterAsync(ownerClient, "push-owner"));

        var configuration = await ownerClient.GetAsync(
            "/api/notifications/web-push/configuration");
        Assert.Equal(HttpStatusCode.OK, configuration.StatusCode);
        using (var json = JsonDocument.Parse(
            await configuration.Content.ReadAsStringAsync()))
        {
            Assert.True(json.RootElement.GetProperty("isConfigured").GetBoolean());
            Assert.False(string.IsNullOrWhiteSpace(
                json.RootElement.GetProperty("publicKey").GetString()));
        }

        var invalid = await ownerClient.PostAsJsonAsync(
            "/api/notifications/web-push/subscriptions",
            NewSubscription("https://example.com/not-allowed"));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var endpoint =
            $"https://fcm.googleapis.com/fcm/send/{Guid.NewGuid():N}";
        var register = await ownerClient.PostAsJsonAsync(
            "/api/notifications/web-push/subscriptions",
            NewSubscription(endpoint));
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);

        var duplicate = await ownerClient.PostAsJsonAsync(
            "/api/notifications/web-push/subscriptions",
            NewSubscription(endpoint, "Updated integration browser"));
        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);

        using (var list = await GetSubscriptionsAsync(ownerClient))
        {
            var item = Assert.Single(
                list.RootElement.EnumerateArray().ToArray());
            Assert.Equal(
                "Updated integration browser",
                item.GetProperty("deviceName").GetString());
            Assert.False(item.TryGetProperty("endpoint", out _));
            Assert.False(item.TryGetProperty("p256dh", out _));
            Assert.False(item.TryGetProperty("auth", out _));
        }

        using var otherClient = _factory.CreateClient();
        otherClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                await RegisterAsync(otherClient, "push-other"));
        var otherDelete = await otherClient.SendAsync(
            DeleteSubscriptionRequest(endpoint));
        Assert.Equal(HttpStatusCode.NoContent, otherDelete.StatusCode);
        using (var ownerList = await GetSubscriptionsAsync(ownerClient))
        {
            Assert.Single(ownerList.RootElement.EnumerateArray().ToArray());
        }

        var remove = await ownerClient.SendAsync(
            DeleteSubscriptionRequest(endpoint));
        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
        var removeAgain = await ownerClient.SendAsync(
            DeleteSubscriptionRequest(endpoint));
        Assert.Equal(HttpStatusCode.NoContent, removeAgain.StatusCode);
        using var emptyList = await GetSubscriptionsAsync(ownerClient);
        Assert.Empty(emptyList.RootElement.EnumerateArray().ToArray());
    }

    private async Task<string> RegisterAsync(
        HttpClient client,
        string prefix)
    {
        var email = $"{prefix}-{Guid.NewGuid():N}@example.com";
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
                displayName = "Web Push User",
            });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        using var document = JsonDocument.Parse(
            await register.Content.ReadAsStringAsync());
        return document.RootElement
            .GetProperty("accessToken")
            .GetString()!;
    }

    private static object NewSubscription(
        string endpoint,
        string deviceName = "Integration browser")
    {
        var publicKey = new byte[65];
        publicKey[0] = 4;
        return new
        {
            endpoint,
            p256dh = ToBase64Url(publicKey),
            auth = ToBase64Url(new byte[16]),
            deviceName,
        };
    }

    private static HttpRequestMessage DeleteSubscriptionRequest(
        string endpoint)
        => new(HttpMethod.Delete, "/api/notifications/web-push/subscriptions")
        {
            Content = JsonContent.Create(new { endpoint }),
        };

    private static async Task<JsonDocument> GetSubscriptionsAsync(
        HttpClient client)
    {
        var response = await client.GetAsync(
            "/api/notifications/web-push/subscriptions");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());
    }

    private static string ToBase64Url(byte[] bytes)
        => Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
