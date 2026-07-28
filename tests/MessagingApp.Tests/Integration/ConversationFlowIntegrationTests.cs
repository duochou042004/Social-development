using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace MessagingApp.Tests.Integration;

[Collection(IntegrationCollection.Name)]
public class ConversationFlowIntegrationTests
{
    private readonly ApiWebApplicationFactory _factory;

    public ConversationFlowIntegrationTests(
        ApiWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Archive_IsPrivateAuthorizedAndReversible()
    {
        var messageService = new Mock<IMessageService>();
        messageService
            .Setup(service => service.GetLastMessageAsync(It.IsAny<Guid>()))
            .ReturnsAsync((MessageDto?)null);
        using var conversationFactory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                foreach (var descriptor in services
                             .Where(descriptor =>
                                 descriptor.ServiceType
                                 == typeof(IMessageService))
                             .ToList())
                {
                    services.Remove(descriptor);
                }

                services.AddSingleton(messageService.Object);
            }));
        using var firstClient = Client(conversationFactory);
        using var secondClient = Client(conversationFactory);
        using var outsiderClient = Client(conversationFactory);
        var first = await RegisterAsync(firstClient, "First User");
        var second = await RegisterAsync(secondClient, "Second User");
        var outsider = await RegisterAsync(outsiderClient, "Outsider");
        Authorize(firstClient, first.AccessToken);
        Authorize(secondClient, second.AccessToken);
        Authorize(outsiderClient, outsider.AccessToken);

        var create = await firstClient.PostAsJsonAsync(
            "/api/conversations",
            new { participantUserId = second.UserId });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var createdDocument = JsonDocument.Parse(
            await create.Content.ReadAsStringAsync());
        var conversationId = createdDocument.RootElement
            .GetProperty("id")
            .GetGuid();

        Assert.True(
            await ListContainsAsync(secondClient, conversationId));

        var outsiderDelete = await outsiderClient.DeleteAsync(
            $"/api/conversations/{conversationId}");
        Assert.Equal(HttpStatusCode.NotFound, outsiderDelete.StatusCode);
        Assert.True(
            await ListContainsAsync(firstClient, conversationId));

        var archive = await firstClient.DeleteAsync(
            $"/api/conversations/{conversationId}");
        Assert.Equal(HttpStatusCode.NoContent, archive.StatusCode);
        Assert.False(
            await ListContainsAsync(firstClient, conversationId));
        Assert.True(
            await ListContainsAsync(secondClient, conversationId));

        var repeatArchive = await firstClient.DeleteAsync(
            $"/api/conversations/{conversationId}");
        Assert.Equal(HttpStatusCode.NoContent, repeatArchive.StatusCode);

        var reopen = await firstClient.PostAsJsonAsync(
            "/api/conversations",
            new { participantUserId = second.UserId });
        Assert.Equal(HttpStatusCode.Created, reopen.StatusCode);
        using var reopenedDocument = JsonDocument.Parse(
            await reopen.Content.ReadAsStringAsync());
        Assert.Equal(
            conversationId,
            reopenedDocument.RootElement.GetProperty("id").GetGuid());
        Assert.True(
            await ListContainsAsync(firstClient, conversationId));
    }

    private static HttpClient Client(
        WebApplicationFactory<Program> factory)
        => factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = true,
        });

    private async Task<RegisteredUser> RegisterAsync(
        HttpClient client,
        string displayName)
    {
        var email = $"conversation-{Guid.NewGuid():N}@example.com";
        var send = await client.PostAsJsonAsync(
            "/api/auth/send-otp",
            new { email });
        Assert.Equal(HttpStatusCode.OK, send.StatusCode);
        var otp = _factory.Email.LastOtpFor(email);
        Assert.NotNull(otp);

        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new { email, otp, displayName });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        using var document = JsonDocument.Parse(
            await register.Content.ReadAsStringAsync());
        return new RegisteredUser(
            document.RootElement.GetProperty("accessToken").GetString()!,
            document.RootElement
                .GetProperty("user")
                .GetProperty("id")
                .GetGuid());
    }

    private static void Authorize(
        HttpClient client,
        string accessToken)
    {
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);
    }

    private static async Task<bool> ListContainsAsync(
        HttpClient client,
        Guid conversationId)
    {
        var response = await client.GetAsync("/api/conversations");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());
        return document.RootElement
            .EnumerateArray()
            .Any(conversation =>
                conversation.GetProperty("id").GetGuid()
                == conversationId);
    }

    private sealed record RegisteredUser(
        string AccessToken,
        Guid UserId);
}
