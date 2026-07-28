using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace MessagingApp.Tests;

public class ConversationServiceTests
{
    [Fact]
    public async Task ArchiveConversation_HidesOnlyTheRequestingUsersMembership()
    {
        await using var dbContext = CreateContext();
        var (conversation, firstUser, secondUser) = SeedConversation(dbContext);
        var service = CreateService(dbContext);

        var archived = await service.ArchiveConversationAsync(
            conversation.Id,
            firstUser.Id);

        Assert.True(archived);
        var firstMembership = await MembershipAsync(
            dbContext,
            conversation.Id,
            firstUser.Id);
        var secondMembership = await MembershipAsync(
            dbContext,
            conversation.Id,
            secondUser.Id);
        Assert.True(firstMembership.IsArchived);
        Assert.NotNull(firstMembership.ArchivedAt);
        Assert.Equal(0, firstMembership.UnreadCount);
        Assert.False(secondMembership.IsArchived);

        Assert.Empty(
            await service.GetUserConversationsAsync(firstUser.Id));
        Assert.Single(
            await service.GetUserConversationsAsync(secondUser.Id));
        Assert.True(
            await service.ArchiveConversationAsync(
                conversation.Id,
                firstUser.Id));
        Assert.False(
            await service.ArchiveConversationAsync(
                conversation.Id,
                Guid.NewGuid()));
    }

    [Fact]
    public async Task IncrementUnreadCount_RestoresAnArchivedConversation()
    {
        await using var dbContext = CreateContext();
        var (conversation, firstUser, _) = SeedConversation(dbContext);
        var membership = await MembershipAsync(
            dbContext,
            conversation.Id,
            firstUser.Id);
        membership.IsArchived = true;
        membership.ArchivedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync();
        var service = CreateService(dbContext);

        await service.IncrementUnreadCountAsync(
            conversation.Id,
            firstUser.Id);

        Assert.False(membership.IsArchived);
        Assert.Null(membership.ArchivedAt);
        Assert.Equal(4, membership.UnreadCount);
    }

    [Fact]
    public async Task ReopeningOneToOneConversation_RestoresExistingConversation()
    {
        await using var dbContext = CreateContext();
        var (conversation, firstUser, secondUser) = SeedConversation(dbContext);
        var membership = await MembershipAsync(
            dbContext,
            conversation.Id,
            firstUser.Id);
        membership.IsArchived = true;
        membership.ArchivedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync();
        var service = CreateService(dbContext);

        var reopened = await service.GetOrCreateOneToOneConversationAsync(
            firstUser.Id,
            secondUser.Id);

        Assert.NotNull(reopened);
        Assert.Equal(conversation.Id, reopened.Id);
        Assert.False(membership.IsArchived);
        Assert.Null(membership.ArchivedAt);
        Assert.Single(await dbContext.Conversations.ToListAsync());
    }

    private static MessagingDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<MessagingDbContext>()
            .UseInMemoryDatabase($"conversation-tests-{Guid.NewGuid():N}")
            .Options;
        return new MessagingDbContext(options);
    }

    private static ConversationService CreateService(
        MessagingDbContext dbContext)
    {
        var messageService = new Mock<IMessageService>();
        messageService
            .Setup(service => service.GetLastMessageAsync(It.IsAny<Guid>()))
            .ReturnsAsync((MessagingApp.Api.DTOs.MessageDto?)null);

        return new ConversationService(
            dbContext,
            messageService.Object,
            NullLogger<ConversationService>.Instance);
    }

    private static (
        Conversation Conversation,
        User FirstUser,
        User SecondUser) SeedConversation(MessagingDbContext dbContext)
    {
        var firstUser = new User
        {
            Id = Guid.NewGuid(),
            Email = $"first-{Guid.NewGuid():N}@example.com",
            DisplayName = "First User",
        };
        var secondUser = new User
        {
            Id = Guid.NewGuid(),
            Email = $"second-{Guid.NewGuid():N}@example.com",
            DisplayName = "Second User",
        };
        var conversation = new Conversation
        {
            Id = Guid.NewGuid(),
            Type = "OneToOne",
        };
        dbContext.Users.AddRange(firstUser, secondUser);
        dbContext.Conversations.Add(conversation);
        dbContext.UserConversations.AddRange(
            new UserConversation
            {
                Id = Guid.NewGuid(),
                ConversationId = conversation.Id,
                UserId = firstUser.Id,
                UnreadCount = 3,
            },
            new UserConversation
            {
                Id = Guid.NewGuid(),
                ConversationId = conversation.Id,
                UserId = secondUser.Id,
                UnreadCount = 2,
            });
        dbContext.SaveChanges();
        return (conversation, firstUser, secondUser);
    }

    private static Task<UserConversation> MembershipAsync(
        MessagingDbContext dbContext,
        Guid conversationId,
        Guid userId)
        => dbContext.UserConversations.SingleAsync(membership =>
            membership.ConversationId == conversationId
            && membership.UserId == userId);
}
