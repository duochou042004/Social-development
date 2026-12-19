using System.Security.Claims;
using System.Text.Json;
using MessagingApp.Api.Controllers;
using MessagingApp.Api.Data;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Hubs;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using MessagingApp.Tests.Characterization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;
using static MessagingApp.Tests.Characterization.CharacterizationData;

namespace MessagingApp.Tests;

// T3.1 (F-04, DEVELOPMENT_PLAN S1): the public send command carries no trusted fields,
// media must be owned by the sender (or be a known sticker / Giphy GIF), and unknown
// types are rejected.
public class MessageCommandBoundaryTests
{
    private readonly MessagingDbContext _db = CreateContext();
    private readonly InMemoryMessageStore _store = new();
    private readonly User _alice;
    private readonly User _bob;
    private readonly Conversation _conversation;

    public MessageCommandBoundaryTests()
    {
        _alice = AddUser(_db, "Alice");
        _bob = AddUser(_db, "Bob");
        _conversation = AddOneToOne(_db, _alice, _bob);
    }

    private MessageService Service => new(
        _store.Context, _db, Mock.Of<IPushNotificationService>(), NullLogger<MessageService>.Instance);

    private Guid AddAsset(User owner)
    {
        var asset = new MediaAsset { Id = Guid.NewGuid(), OwnerId = owner.Id, Kind = "image", StorageKey = "k" };
        _db.MediaAssets.Add(asset);
        _db.SaveChanges();
        return asset.Id;
    }

    private Task<MessageDto> Send(string type, string? mediaUrl = null, string? thumbnailUrl = null)
        => Service.CreateMessageAsync(_alice.Id, new SendMessageRequest
        {
            ConversationId = _conversation.Id,
            Type = type,
            MediaUrl = mediaUrl,
            ThumbnailUrl = thumbnailUrl,
        });

    private async Task AssertRejected(string type, string? mediaUrl = null, string? thumbnailUrl = null)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Send(type, mediaUrl, thumbnailUrl));
        Assert.Empty(_store.All());
    }

    [Fact]
    public void ClientJson_CannotSetServerOwnedFields()
    {
        var json = $$"""
            {"conversationId":"{{Guid.NewGuid()}}","groupId":"{{Guid.NewGuid()}}","isForwarded":true,
             "isSystemMessage":true,"systemMessageType":"remove_member","content":"x"}
            """;

        var request = JsonSerializer.Deserialize<SendMessageRequest>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

        Assert.False(request.IsForwarded);
        Assert.Null(typeof(SendMessageRequest).GetProperty("IsSystemMessage"));
        Assert.Null(typeof(SendMessageRequest).GetProperty("SystemMessageType"));
        Assert.Null(typeof(SendMessageRequest).GetProperty("GroupId"));
    }

    [Theory]
    [InlineData("system")]
    [InlineData("poll")]
    [InlineData("")]
    public Task UnknownOrServerOnlyType_IsRejected(string type) => AssertRejected(type);

    [Fact]
    public Task TextWithMedia_IsRejected() => AssertRejected("text", "https://evil.example/x.png");

    private const string BaseUrl = "https://chat.example";

    private MessageService ServiceWithBaseUrl => new(
        _store.Context, _db, Mock.Of<IPushNotificationService>(), NullLogger<MessageService>.Instance,
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Deployment:PublicBaseUrl"] = BaseUrl + "/",
        }).Build());

    [Theory]
    [InlineData("https://chat.example")]
    [InlineData("")]
    [InlineData("https://evil.example")]
    public async Task OwnAsset_IsStoredWithTheCanonicalServerUrl(string clientHost)
    {
        var assetId = AddAsset(_alice);

        var dto = await ServiceWithBaseUrl.CreateMessageAsync(_alice.Id, new SendMessageRequest
        {
            ConversationId = _conversation.Id,
            Type = "image",
            MediaUrl = $"{clientHost}/api/media/assets/{assetId:D}",
            ThumbnailUrl = $"{clientHost}/api/media/assets/{assetId:D}/thumbnail",
        });

        var stored = _store.Get(dto.Id);
        Assert.Equal($"{BaseUrl}/api/media/assets/{assetId:D}", stored.MediaUrl);
        Assert.Equal($"{BaseUrl}/api/media/assets/{assetId:D}/thumbnail", stored.ThumbnailUrl);
    }

    [Fact]
    public async Task OwnVideo_PlaceholderThumbnailOnAForeignHost_IsStoredOnTheServerHost()
    {
        var assetId = AddAsset(_alice);

        var dto = await ServiceWithBaseUrl.CreateMessageAsync(_alice.Id, new SendMessageRequest
        {
            ConversationId = _conversation.Id,
            Type = "video",
            MediaUrl = $"/api/media/assets/{assetId:D}",
            ThumbnailUrl = "https://evil.example/media/thumbnails/video_placeholder.svg",
        });

        Assert.Equal($"{BaseUrl}/media/thumbnails/video_placeholder.svg", _store.Get(dto.Id).ThumbnailUrl);
    }

    [Fact]
    public async Task WithoutConfiguration_TheDefaultPublicBaseUrlIsUsed()
    {
        var assetId = AddAsset(_alice);

        var dto = await Send("voice", $"https://evil.example/api/media/assets/{assetId:D}");

        Assert.Equal($"http://localhost:5071/api/media/assets/{assetId:D}", _store.Get(dto.Id).MediaUrl);
    }

    [Fact]
    public Task ProtocolRelativeAssetUrl_IsRejected()
        => AssertRejected("image", $"//evil.example/api/media/assets/{AddAsset(_alice):D}");

    [Fact]
    public Task AssetOfAnotherUser_IsRejected()
        => AssertRejected("image", $"/api/media/assets/{AddAsset(_bob):D}");

    [Fact]
    public Task ThumbnailOfAnotherAsset_IsRejected()
        => AssertRejected("image", $"/api/media/assets/{AddAsset(_alice):D}", $"/api/media/assets/{AddAsset(_alice):D}/thumbnail");

    [Theory]
    [InlineData("https://evil.example/a.png")]
    [InlineData("/media/uploads/someone-else.png")]
    [InlineData(null)]
    public Task MediaOutsideTheAssetStore_IsRejected(string? mediaUrl) => AssertRejected("file", mediaUrl);

    [Theory]
    [InlineData("https://media1.giphy.com/media/abc/giphy.gif", true)]
    [InlineData("https://giphy.com/gifs/abc", true)]
    [InlineData("http://media1.giphy.com/media/abc/giphy.gif", false)]
    [InlineData("https://giphy.com.evil.example/a.gif", false)]
    [InlineData("https://evil.example/a.gif", false)]
    public async Task Gif_MustBeAGiphyHttpsUrl(string url, bool accepted)
    {
        if (accepted)
        {
            await Send("gif", url);
            Assert.Single(_store.All());
        }
        else
        {
            await AssertRejected("gif", url);
        }
    }

    [Fact]
    public async Task Sticker_MustBeKnown()
    {
        _db.Stickers.Add(new Sticker { Id = Guid.NewGuid(), StickerPackId = Guid.NewGuid(), ImageUrl = "https://em-content.zobj.net/a.png" });
        _db.SaveChanges();

        await AssertRejected("sticker", "https://evil.example/a.png");
        await Send("sticker", "https://em-content.zobj.net/a.png");
        Assert.Single(_store.All());
    }

    [Fact]
    public async Task ServerForward_KeepsTheOriginalMedia()
    {
        var dto = await Service.CreateMessageAsync(_alice.Id, new SendMessageRequest
        {
            ConversationId = _conversation.Id,
            Type = "image",
            MediaUrl = $"/api/media/assets/{AddAsset(_bob):D}",
            IsForwarded = true,
        });

        Assert.True(_store.Get(dto.Id).IsForwarded);
    }

    [Fact]
    public async Task ScheduledMessage_IsValidatedLikeASend()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Service.CreateScheduledMessageAsync(_alice.Id, new SendMessageRequest
        {
            ConversationId = _conversation.Id,
            Type = "image",
            MediaUrl = "https://evil.example/a.png",
        }, DateTime.UtcNow.AddHours(1)));

        Assert.Empty(_store.All());
    }

    [Fact]
    public async Task GroupId_IsDerivedFromTheConversation()
    {
        var group = AddGroup(_db, _alice);

        var dto = await Service.CreateMessageAsync(_alice.Id, new SendMessageRequest
        {
            ConversationId = group.ConversationId,
            Content = "hi",
        });

        Assert.Equal(group.Id, _store.Get(dto.Id).GroupId);
    }

    [Fact]
    public async Task ChannelPost_WithRejectedContent_Returns400ProblemDetails()
    {
        var channels = new Mock<IChannelService>();
        channels
            .Setup(c => c.CreatePostAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<ChannelPostRequest>()))
            .ThrowsAsync(new ArgumentException("Unknown message type."));
        var controller = new ChannelsController(channels.Object, Mock.Of<IHubContext<ChatHub>>(), Mock.Of<IConnectionRegistry>())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, _alice.Id.ToString()) })),
                    RequestServices = new ServiceCollection().AddLogging().AddControllers().Services.BuildServiceProvider(),
                },
            },
        };

        var result = await controller.CreatePost(Guid.NewGuid(), new ChannelPostRequest { Type = "poll" });

        var problem = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
        Assert.IsType<ProblemDetails>(problem.Value);
    }
}
