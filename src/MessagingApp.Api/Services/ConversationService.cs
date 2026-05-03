using Microsoft.EntityFrameworkCore;
using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using MessagingApp.Api.DTOs;

namespace MessagingApp.Api.Services;

public interface IConversationService
{
    Task<ConversationDto?> CreateConversationAsync(Guid currentUserId, CreateConversationRequest request);
    Task<ConversationDto?> GetConversationByIdAsync(Guid conversationId, Guid currentUserId);
    Task<List<ConversationListDto>> GetUserConversationsAsync(Guid userId);
    Task<ConversationDto?> GetOrCreateOneToOneConversationAsync(Guid user1Id, Guid user2Id);
    Task IncrementUnreadCountAsync(Guid conversationId, Guid userId);
    Task ResetUnreadCountAsync(Guid conversationId, Guid userId);
}

public class ConversationService : IConversationService
{
    private readonly MessagingDbContext _dbContext;
    private readonly IMessageService _messageService;
    private readonly ILogger<ConversationService> _logger;

    public ConversationService(
        MessagingDbContext dbContext,
        IMessageService messageService,
        ILogger<ConversationService> logger)
    {
        _dbContext = dbContext;
        _messageService = messageService;
        _logger = logger;
    }

    public async Task<ConversationDto?> CreateConversationAsync(Guid currentUserId, CreateConversationRequest request)
    {
        // Check if conversation already exists
        var existingConversation = await GetOrCreateOneToOneConversationAsync(currentUserId, request.ParticipantUserId);
        return existingConversation;
    }

    public async Task<ConversationDto?> GetConversationByIdAsync(Guid conversationId, Guid currentUserId)
    {
        var conversation = await _dbContext.Conversations
            .Include(c => c.UserConversations)
            .ThenInclude(uc => uc.User)
            .FirstOrDefaultAsync(c => c.Id == conversationId);

        if (conversation == null)
        {
            return null;
        }

        // Check if current user is part of conversation
        var userConversation = conversation.UserConversations
            .FirstOrDefault(uc => uc.UserId == currentUserId);

        if (userConversation == null)
        {
            _logger.LogWarning("User {UserId} not authorized for conversation {ConversationId}", 
                currentUserId, conversationId);
            return null;
        }

        var lastMessage = await _messageService.GetLastMessageAsync(conversationId);

        return new ConversationDto
        {
            Id = conversation.Id,
            Type = conversation.Type,
            CreatedAt = conversation.CreatedAt,
            Participants = conversation.UserConversations.Select(uc => new UserDto
            {
                Id = uc.User.Id,
                PhoneNumber = uc.User.PhoneNumber,
                DisplayName = uc.User.DisplayName,
                AvatarUrl = uc.User.AvatarUrl,
                CreatedAt = uc.User.CreatedAt,
                LastSeenAt = uc.User.LastSeenAt
            }).ToList(),
            LastMessage = lastMessage,
            UnreadCount = userConversation.UnreadCount
        };
    }

    public async Task<List<ConversationListDto>> GetUserConversationsAsync(Guid userId)
    {
        var userConversations = await _dbContext.UserConversations
            .Include(uc => uc.Conversation)
            .ThenInclude(c => c.UserConversations)
            .ThenInclude(uc => uc.User)
            .Where(uc => uc.UserId == userId)
            .OrderByDescending(uc => uc.Conversation.CreatedAt)
            .ToListAsync();

        var result = new List<ConversationListDto>();

        foreach (var uc in userConversations)
        {
            var otherUser = uc.Conversation.UserConversations
                .Where(x => x.UserId != userId)
                .Select(x => x.User)
                .FirstOrDefault();

            var lastMessage = await _messageService.GetLastMessageAsync(uc.ConversationId);

            result.Add(new ConversationListDto
            {
                Id = uc.Conversation.Id,
                Type = uc.Conversation.Type,
                OtherUser = otherUser != null ? new UserDto
                {
                    Id = otherUser.Id,
                    PhoneNumber = otherUser.PhoneNumber,
                    DisplayName = otherUser.DisplayName,
                    AvatarUrl = otherUser.AvatarUrl,
                    CreatedAt = otherUser.CreatedAt,
                    LastSeenAt = otherUser.LastSeenAt
                } : null,
                LastMessage = lastMessage,
                UnreadCount = uc.UnreadCount,
                CreatedAt = uc.Conversation.CreatedAt
            });
        }

        return result;
    }

    public async Task<ConversationDto?> GetOrCreateOneToOneConversationAsync(Guid user1Id, Guid user2Id)
    {
        // Check if conversation already exists
        var existingConversation = await _dbContext.UserConversations
            .Include(uc => uc.Conversation)
            .ThenInclude(c => c.UserConversations)
            .ThenInclude(uc => uc.User)
            .Where(uc => uc.UserId == user1Id)
            .Select(uc => uc.Conversation)
            .Where(c => c.Type == "OneToOne" && 
                   c.UserConversations.Any(uc => uc.UserId == user2Id))
            .FirstOrDefaultAsync();

        if (existingConversation != null)
        {
            var lastMessage = await _messageService.GetLastMessageAsync(existingConversation.Id);
            var userConv = existingConversation.UserConversations.First(uc => uc.UserId == user1Id);

            return new ConversationDto
            {
                Id = existingConversation.Id,
                Type = existingConversation.Type,
                CreatedAt = existingConversation.CreatedAt,
                Participants = existingConversation.UserConversations.Select(uc => new UserDto
                {
                    Id = uc.User.Id,
                    PhoneNumber = uc.User.PhoneNumber,
                    DisplayName = uc.User.DisplayName,
                    AvatarUrl = uc.User.AvatarUrl,
                    CreatedAt = uc.User.CreatedAt,
                    LastSeenAt = uc.User.LastSeenAt
                }).ToList(),
                LastMessage = lastMessage,
                UnreadCount = userConv.UnreadCount
            };
        }

        // Create new conversation
        var conversation = new Conversation
        {
            Type = "OneToOne",
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Conversations.Add(conversation);
        await _dbContext.SaveChangesAsync();

        // Add participants
        var userConversation1 = new UserConversation
        {
            UserId = user1Id,
            ConversationId = conversation.Id,
            JoinedAt = DateTime.UtcNow
        };

        var userConversation2 = new UserConversation
        {
            UserId = user2Id,
            ConversationId = conversation.Id,
            JoinedAt = DateTime.UtcNow
        };

        _dbContext.UserConversations.AddRange(userConversation1, userConversation2);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("New conversation created: {ConversationId} between {User1Id} and {User2Id}", 
            conversation.Id, user1Id, user2Id);

        // Reload with users
        var newConversation = await _dbContext.Conversations
            .Include(c => c.UserConversations)
            .ThenInclude(uc => uc.User)
            .FirstAsync(c => c.Id == conversation.Id);

        return new ConversationDto
        {
            Id = newConversation.Id,
            Type = newConversation.Type,
            CreatedAt = newConversation.CreatedAt,
            Participants = newConversation.UserConversations.Select(uc => new UserDto
            {
                Id = uc.User.Id,
                PhoneNumber = uc.User.PhoneNumber,
                DisplayName = uc.User.DisplayName,
                AvatarUrl = uc.User.AvatarUrl,
                CreatedAt = uc.User.CreatedAt,
                LastSeenAt = uc.User.LastSeenAt
            }).ToList(),
            LastMessage = null,
            UnreadCount = 0
        };
    }

    public async Task IncrementUnreadCountAsync(Guid conversationId, Guid userId)
    {
        var userConversation = await _dbContext.UserConversations
            .FirstOrDefaultAsync(uc => uc.ConversationId == conversationId && uc.UserId == userId);

        if (userConversation != null)
        {
            userConversation.UnreadCount++;
            await _dbContext.SaveChangesAsync();
        }
    }

    public async Task ResetUnreadCountAsync(Guid conversationId, Guid userId)
    {
        var userConversation = await _dbContext.UserConversations
            .FirstOrDefaultAsync(uc => uc.ConversationId == conversationId && uc.UserId == userId);

        if (userConversation != null)
        {
            userConversation.UnreadCount = 0;
            await _dbContext.SaveChangesAsync();
        }
    }
}
