using MessagingApp.Api.Data;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace MessagingApp.Tests.Characterization;

// Seeding helpers for the characterization tests (T1.3). Each test gets its own
// EF InMemory database; nothing is shared between tests.
internal static class CharacterizationData
{
    public static MessagingDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<MessagingDbContext>()
            .UseInMemoryDatabase($"characterization-{Guid.NewGuid():N}")
            .Options;
        return new MessagingDbContext(options);
    }

    public static User AddUser(MessagingDbContext db, string displayName, bool showReadReceipts = true)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"{displayName.ToLowerInvariant().Replace(' ', '-')}-{Guid.NewGuid():N}@example.test",
            DisplayName = displayName,
            ShowReadReceipts = showReadReceipts,
        };
        db.Users.Add(user);
        db.SaveChanges();
        return user;
    }

    public static Conversation AddOneToOne(MessagingDbContext db, User first, User second)
    {
        var conversation = new Conversation { Id = Guid.NewGuid(), Type = "OneToOne" };
        db.Conversations.Add(conversation);
        db.UserConversations.Add(new UserConversation { Id = Guid.NewGuid(), UserId = first.Id, ConversationId = conversation.Id });
        db.UserConversations.Add(new UserConversation { Id = Guid.NewGuid(), UserId = second.Id, ConversationId = conversation.Id });
        db.SaveChanges();
        return conversation;
    }

    // Creates a group (or channel) with its conversation, settings, memberships and
    // conversation rows. The owner is added with role "Owner".
    public static Group AddGroup(
        MessagingDbContext db,
        User owner,
        string type = "Group",
        string whoCanSendMessage = "AllMembers",
        string name = "Team")
    {
        var conversation = new Conversation { Id = Guid.NewGuid(), Type = type };
        var group = new Group
        {
            Id = Guid.NewGuid(),
            ConversationId = conversation.Id,
            Name = name,
            OwnerId = owner.Id,
            Type = type,
        };
        group.Settings = new GroupSettings { GroupId = group.Id, WhoCanSendMessage = whoCanSendMessage };
        db.Conversations.Add(conversation);
        db.Groups.Add(group);
        db.SaveChanges();
        AddMember(db, group, owner, "Owner");
        return group;
    }

    public static UserGroup AddMember(
        MessagingDbContext db,
        Group group,
        User user,
        string role = "Member",
        string notificationLevel = "All",
        DateTime? mutedUntil = null,
        bool isBanned = false,
        bool isApproved = true)
    {
        var membership = new UserGroup
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            UserId = user.Id,
            Role = role,
            NotificationLevel = notificationLevel,
            MutedUntil = mutedUntil,
            IsBanned = isBanned,
            IsApproved = isApproved,
        };
        db.UserGroups.Add(membership);
        if (!isBanned && isApproved)
        {
            db.UserConversations.Add(new UserConversation
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                ConversationId = group.ConversationId,
            });
        }

        db.SaveChanges();
        return membership;
    }

    public static Message NewMessage(Guid conversationId, Guid senderId, string content = "hello", DateTime? createdAt = null)
        => new()
        {
            ConversationId = conversationId,
            SenderId = senderId,
            Content = content,
            Type = "text",
            Status = "sent",
            CreatedAt = createdAt ?? DateTime.UtcNow,
        };

    public static PublicUserDto Participant(User user) => new() { Id = user.Id, DisplayName = user.DisplayName };
}
