using MessagingApp.Api.DTOs;

namespace MessagingApp.Api.Services;

public interface IChannelService
{
    Task<ChannelDto?> CreateChannelAsync(Guid currentUserId, CreateChannelRequest request);
    Task<ChannelDto?> GetChannelAsync(Guid channelId, Guid currentUserId);
    Task<List<ChannelDto>> ExploreChannelsAsync(Guid currentUserId, string? query, string? category, int skip = 0, int limit = 50);
    Task<bool> SubscribeAsync(Guid channelId, Guid currentUserId);
    Task<bool> UnsubscribeAsync(Guid channelId, Guid currentUserId);
    Task<MessageDto?> CreatePostAsync(Guid channelId, Guid currentUserId, ChannelPostRequest request);
    Task<ReadReceiptResult?> TrackViewAsync(Guid channelId, string postId, Guid currentUserId);
}
