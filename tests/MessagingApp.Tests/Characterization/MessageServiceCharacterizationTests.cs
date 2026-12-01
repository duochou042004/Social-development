using MessagingApp.Api.Data;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;
using static MessagingApp.Tests.Characterization.CharacterizationData;

namespace MessagingApp.Tests.Characterization;

// Characterization tests for MessageService (T1.3, F-21): they pin the behaviour of
// the code as it is on develop. Known defects are written as skipped tests that
// assert the intended behaviour; the Skip text names the finding. Fixing the
// finding means removing the Skip.
public class MessageServiceCharacterizationTests
{
    private readonly MessagingDbContext _db = CreateContext();
    private readonly InMemoryMessageStore _store = new();
    private readonly Mock<IPushNotificationService> _push = new();
    private readonly List<(List<Guid> Recipients, PushNotificationPayload Payload)> _pushes = new();

    public MessageServiceCharacterizationTests()
    {
        _push
            .Setup(p => p.SendToUsersAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<PushNotificationPayload>()))
            .Callback((IEnumerable<Guid> users, PushNotificationPayload payload) => _pushes.Add((users.ToList(), payload)))
            .ReturnsAsync(1);
    }

    private MessageService Service => new(_store.Context, _db, _push.Object, NullLogger<MessageService>.Instance);

    // ---- send ----------------------------------------------------------------

    [Fact]
    public async Task CreateMessage_ByOneToOneParticipant_StoresSentMessageAndPushesTheOtherParticipant()
    {
        var alice = AddUser(_db, "Alice");
        var bob = AddUser(_db, "Bob");
        var conversation = AddOneToOne(_db, alice, bob);

        var dto = await Service.CreateMessageAsync(alice.Id, new SendMessageRequest
        {
            ConversationId = conversation.Id,
            Content = "hi bob",
            TempId = "tmp-1",
            Mentions = new List<Guid> { bob.Id, bob.Id },
        });

        var stored = _store.Get(dto.Id);
        Assert.Equal("sent", stored.Status);
        Assert.Equal("tmp-1", stored.TempId);
        Assert.Null(stored.GroupId);
        Assert.Equal(new[] { bob.Id }, stored.Mentions);
        Assert.Equal("Alice", dto.SenderDisplayName);
        Assert.Equal("sent", dto.Status);

        var push = Assert.Single(_pushes);
        Assert.Equal(new[] { bob.Id }, push.Recipients);
        Assert.Equal("Alice", push.Payload.Title);
        Assert.Equal(conversation.Id, push.Payload.ConversationId);
        Assert.Equal(dto.Id, push.Payload.MessageId);
        Assert.Equal($"conv:{conversation.Id}", push.Payload.Tag);
    }

    [Fact]
    public async Task CreateMessage_ByNonParticipant_ThrowsAndStoresNothing()
    {
        var alice = AddUser(_db, "Alice");
        var bob = AddUser(_db, "Bob");
        var mallory = AddUser(_db, "Mallory");
        var conversation = AddOneToOne(_db, alice, bob);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Service.CreateMessageAsync(
            mallory.Id,
            new SendMessageRequest { ConversationId = conversation.Id, Content = "x" }));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Service.CreateMessageAsync(
            alice.Id,
            new SendMessageRequest { ConversationId = Guid.NewGuid(), Content = "x" }));

        Assert.Equal(0, _store.Count);
        Assert.Empty(_pushes);
    }

    [Fact]
    public async Task CreateMessage_InGroup_SetsGroupIdAndPushesByNotificationLevelMuteAndBan()
    {
        var owner = AddUser(_db, "Owner");
        var group = AddGroup(_db, owner, name: "Team");
        var all = AddUser(_db, "All");
        var none = AddUser(_db, "None");
        var mentionedOnly = AddUser(_db, "Mentioned");
        var unmentionedOnly = AddUser(_db, "Unmentioned");
        var muted = AddUser(_db, "Muted");
        var expiredMute = AddUser(_db, "ExpiredMute");
        var banned = AddUser(_db, "Banned");
        AddMember(_db, group, all);
        AddMember(_db, group, none, notificationLevel: "None");
        AddMember(_db, group, mentionedOnly, notificationLevel: "MentionOnly");
        AddMember(_db, group, unmentionedOnly, notificationLevel: "MentionOnly");
        AddMember(_db, group, muted, mutedUntil: DateTime.UtcNow.AddHours(1));
        AddMember(_db, group, expiredMute, mutedUntil: DateTime.UtcNow.AddHours(-1));
        AddMember(_db, group, banned, isBanned: true);

        var dto = await Service.CreateMessageAsync(owner.Id, new SendMessageRequest
        {
            ConversationId = group.ConversationId,
            Content = "standup",
            Mentions = new List<Guid> { mentionedOnly.Id },
        });

        Assert.Equal(group.Id, _store.Get(dto.Id).GroupId);
        var push = Assert.Single(_pushes);
        Assert.Equal(
            new[] { all.Id, mentionedOnly.Id, expiredMute.Id }.OrderBy(x => x),
            push.Recipients.OrderBy(x => x));
        Assert.Equal("Owner · Team", push.Payload.Title);
        Assert.Equal(group.Id, push.Payload.GroupId);
    }

    [Fact]
    public async Task CanSendMessage_AppliesGroupAndChannelRules()
    {
        var owner = AddUser(_db, "Owner");
        var admin = AddUser(_db, "Admin");
        var member = AddUser(_db, "Member");
        var muted = AddUser(_db, "Muted");
        var expiredMute = AddUser(_db, "ExpiredMute");
        var banned = AddUser(_db, "Banned");
        var outsider = AddUser(_db, "Outsider");

        var open = AddGroup(_db, owner);
        AddMember(_db, open, member);
        AddMember(_db, open, muted, mutedUntil: DateTime.UtcNow.AddMinutes(5));
        AddMember(_db, open, expiredMute, mutedUntil: DateTime.UtcNow.AddMinutes(-5));
        AddMember(_db, open, banned, isBanned: true);

        var adminsOnly = AddGroup(_db, owner, whoCanSendMessage: "OnlyAdmins");
        AddMember(_db, adminsOnly, admin, role: "Admin");
        AddMember(_db, adminsOnly, member);

        var channel = AddGroup(_db, owner, type: "Channel");
        AddMember(_db, channel, admin, role: "Admin");
        AddMember(_db, channel, member);

        var service = Service;
        Assert.True(await service.CanSendMessageAsync(member.Id, open.ConversationId));
        Assert.False(await service.CanSendMessageAsync(muted.Id, open.ConversationId));
        Assert.True(await service.CanSendMessageAsync(expiredMute.Id, open.ConversationId));
        Assert.False(await service.CanSendMessageAsync(banned.Id, open.ConversationId));
        Assert.False(await service.CanSendMessageAsync(outsider.Id, open.ConversationId));

        Assert.False(await service.CanSendMessageAsync(member.Id, adminsOnly.ConversationId));
        Assert.True(await service.CanSendMessageAsync(admin.Id, adminsOnly.ConversationId));
        Assert.True(await service.CanSendMessageAsync(owner.Id, adminsOnly.ConversationId));

        Assert.False(await service.CanSendMessageAsync(member.Id, channel.ConversationId));
        Assert.True(await service.CanSendMessageAsync(admin.Id, channel.ConversationId));

        open.IsDeleted = true;
        await _db.SaveChangesAsync();
        Assert.False(await service.CanSendMessageAsync(owner.Id, open.ConversationId));
    }

    [Fact]
    public async Task CreateMessage_ReplyTarget_MustBePublishedInTheSameConversation()
    {
        var alice = AddUser(_db, "Alice");
        var bob = AddUser(_db, "Bob");
        var carol = AddUser(_db, "Carol");
        var conversation = AddOneToOne(_db, alice, bob);
        var other = AddOneToOne(_db, alice, carol);
        var original = _store.Seed(NewMessage(conversation.Id, bob.Id, "question"));
        var elsewhere = _store.Seed(NewMessage(other.Id, carol.Id, "elsewhere"));
        var scheduled = NewMessage(conversation.Id, bob.Id, "later");
        scheduled.IsScheduled = true;
        _store.Seed(scheduled);

        var reply = await Service.CreateMessageAsync(alice.Id, new SendMessageRequest
        {
            ConversationId = conversation.Id,
            Content = "answer",
            ReplyToMessageId = original.Id,
        });

        Assert.Equal(original.Id, reply.ReplyToMessageId);
        Assert.Equal("question", reply.ReplyToMessage?.Content);

        await Assert.ThrowsAsync<ArgumentException>(() => Service.CreateMessageAsync(alice.Id, new SendMessageRequest
        {
            ConversationId = conversation.Id,
            Content = "x",
            ReplyToMessageId = elsewhere.Id,
        }));
        await Assert.ThrowsAsync<ArgumentException>(() => Service.CreateMessageAsync(alice.Id, new SendMessageRequest
        {
            ConversationId = conversation.Id,
            Content = "x",
            ReplyToMessageId = scheduled.Id,
        }));
    }

    [Fact]
    public async Task CreateMessage_WhenPushFails_StillStoresAndReturnsTheMessage()
    {
        var alice = AddUser(_db, "Alice");
        var bob = AddUser(_db, "Bob");
        var conversation = AddOneToOne(_db, alice, bob);
        _push
            .Setup(p => p.SendToUsersAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<PushNotificationPayload>()))
            .ThrowsAsync(new InvalidOperationException("push down"));

        var dto = await Service.CreateMessageAsync(alice.Id, new SendMessageRequest
        {
            ConversationId = conversation.Id,
            Content = "still here",
        });

        Assert.Equal("still here", _store.Get(dto.Id).Content);
    }

    [Fact]
    public async Task CreateMessage_SystemMessage_IsStoredWithoutPush()
    {
        // GroupService posts system messages through CreateMessageAsync with
        // IsSystemMessage = true; push dispatch returns early for them.
        var owner = AddUser(_db, "Owner");
        var member = AddUser(_db, "Member");
        var group = AddGroup(_db, owner);
        AddMember(_db, group, member);

        var dto = await Service.CreateMessageAsync(owner.Id, new SendMessageRequest
        {
            ConversationId = group.ConversationId,
            GroupId = group.Id,
            Type = "system",
            Content = "Owner removed Someone from the group",
            IsSystemMessage = true,
            SystemMessageType = "remove_member",
        });

        var stored = _store.Get(dto.Id);
        Assert.True(stored.IsSystemMessage);
        Assert.Equal("remove_member", stored.SystemMessageType);
        Assert.Empty(_pushes);
    }

    // ---- read, delivered, view -------------------------------------------------

    [Fact]
    public async Task MarkMessageRead_ByRecipient_SetsReadStatusAndCountsTheFirstViewOnly()
    {
        var alice = AddUser(_db, "Alice");
        var bob = AddUser(_db, "Bob");
        var conversation = AddOneToOne(_db, alice, bob);
        var message = _store.Seed(NewMessage(conversation.Id, alice.Id));

        Assert.True(await Service.MarkMessageReadAsync(message.Id, bob.Id));
        var afterFirst = _store.Get(message.Id);
        Assert.Equal("read", afterFirst.Status);
        Assert.NotNull(afterFirst.ReadAt);
        Assert.Equal(new[] { bob.Id }, afterFirst.ViewedBy);
        Assert.Equal(1, afterFirst.ViewCount);

        await Service.MarkMessageReadAsync(message.Id, bob.Id);
        var afterSecond = _store.Get(message.Id);
        Assert.Equal(1, afterSecond.ViewCount);
        Assert.Equal(new[] { bob.Id }, afterSecond.ViewedBy);
    }

    [Fact]
    public async Task MarkMessageRead_WithReadReceiptsOff_RecordsTheViewButKeepsTheStatus()
    {
        var alice = AddUser(_db, "Alice");
        var bob = AddUser(_db, "Bob", showReadReceipts: false);
        var conversation = AddOneToOne(_db, alice, bob);
        var message = _store.Seed(NewMessage(conversation.Id, alice.Id));

        Assert.True(await Service.MarkMessageReadAsync(message.Id, bob.Id));

        var stored = _store.Get(message.Id);
        Assert.Equal("sent", stored.Status);
        Assert.Null(stored.ReadAt);
        Assert.Equal(new[] { bob.Id }, stored.ViewedBy);
        Assert.Equal(1, stored.ViewCount);
    }

    [Fact]
    public async Task MarkMessageRead_BySender_AddsViewerWithoutStatusOrCount()
    {
        var alice = AddUser(_db, "Alice");
        var bob = AddUser(_db, "Bob");
        var conversation = AddOneToOne(_db, alice, bob);
        var message = _store.Seed(NewMessage(conversation.Id, alice.Id));

        Assert.True(await Service.MarkMessageReadAsync(message.Id, alice.Id));

        var stored = _store.Get(message.Id);
        Assert.Equal("sent", stored.Status);
        Assert.Equal(0, stored.ViewCount);
        Assert.Equal(new[] { alice.Id }, stored.ViewedBy);
    }

    [Fact]
    public async Task MarkMessageRead_ByNonMemberOrOnScheduledMessage_ReturnsFalseAndChangesNothing()
    {
        var alice = AddUser(_db, "Alice");
        var bob = AddUser(_db, "Bob");
        var mallory = AddUser(_db, "Mallory");
        var conversation = AddOneToOne(_db, alice, bob);
        var message = _store.Seed(NewMessage(conversation.Id, alice.Id));
        var scheduled = NewMessage(conversation.Id, alice.Id);
        scheduled.IsScheduled = true;
        _store.Seed(scheduled);

        Assert.False(await Service.MarkMessageReadAsync(message.Id, mallory.Id));
        Assert.False(await Service.MarkMessageReadAsync(scheduled.Id, bob.Id));

        Assert.Equal("sent", _store.Get(message.Id).Status);
        Assert.Empty(_store.Get(message.Id).ViewedBy!);
        Assert.Empty(_store.Get(scheduled.Id).ViewedBy!);
    }

    [Fact]
    public async Task MarkDelivered_AddsTheRecipientOnceAndIgnoresTheSender()
    {
        var alice = AddUser(_db, "Alice");
        var bob = AddUser(_db, "Bob");
        var conversation = AddOneToOne(_db, alice, bob);
        var message = _store.Seed(NewMessage(conversation.Id, alice.Id));

        Assert.True(await Service.MarkDeliveredAsync(message.Id, bob.Id));
        Assert.False(await Service.MarkDeliveredAsync(message.Id, bob.Id));
        Assert.False(await Service.MarkDeliveredAsync(message.Id, alice.Id));

        Assert.Equal(new[] { bob.Id }, _store.Get(message.Id).DeliveredTo);
        // MarkDelivered does not touch the global status; ChatHub sets it separately.
        Assert.Equal("sent", _store.Get(message.Id).Status);
    }

    [Fact]
    public async Task UpdateMessageStatus_SetsGlobalStatusAndReadAtOnlyForRead()
    {
        var alice = AddUser(_db, "Alice");
        var bob = AddUser(_db, "Bob");
        var conversation = AddOneToOne(_db, alice, bob);
        var message = _store.Seed(NewMessage(conversation.Id, alice.Id));

        Assert.True(await Service.UpdateMessageStatusAsync(message.Id, "delivered"));
        Assert.Equal("delivered", _store.Get(message.Id).Status);
        Assert.Null(_store.Get(message.Id).ReadAt);
        Assert.False(await Service.UpdateMessageStatusAsync(message.Id, "delivered"));

        Assert.True(await Service.UpdateMessageStatusAsync(message.Id, "read"));
        Assert.NotNull(_store.Get(message.Id).ReadAt);
    }

    // ---- queries ------------------------------------------------------------------

    [Fact]
    public async Task GetUnreadMessages_ReturnsPublishedMessagesFromOthersWhoseGlobalStatusIsNotRead()
    {
        var alice = AddUser(_db, "Alice");
        var bob = AddUser(_db, "Bob");
        var conversation = AddOneToOne(_db, alice, bob);
        var sent = _store.Seed(NewMessage(conversation.Id, alice.Id, "sent"));
        var delivered = NewMessage(conversation.Id, alice.Id, "delivered");
        delivered.Status = "delivered";
        _store.Seed(delivered);
        var read = NewMessage(conversation.Id, alice.Id, "read");
        read.Status = "read";
        _store.Seed(read);
        _store.Seed(NewMessage(conversation.Id, bob.Id, "own"));
        var scheduled = NewMessage(conversation.Id, alice.Id, "scheduled");
        scheduled.IsScheduled = true;
        _store.Seed(scheduled);

        var unread = await Service.GetUnreadMessagesAsync(conversation.Id, bob.Id);

        Assert.Equal(new[] { sent.Id, delivered.Id }.OrderBy(x => x), unread.Select(m => m.Id).OrderBy(x => x));
    }

    [Fact]
    public async Task GetPendingMessagesForUser_ExcludesOwnDeliveredViewedDeletedAndScheduledMessages()
    {
        var alice = AddUser(_db, "Alice");
        var bob = AddUser(_db, "Bob");
        var conversation = AddOneToOne(_db, alice, bob);
        var pending = _store.Seed(NewMessage(conversation.Id, alice.Id, "pending", DateTime.UtcNow.AddMinutes(-2)));
        var pendingLater = _store.Seed(NewMessage(conversation.Id, alice.Id, "pending later", DateTime.UtcNow.AddMinutes(-1)));
        _store.Seed(NewMessage(conversation.Id, bob.Id, "own"));
        var delivered = NewMessage(conversation.Id, alice.Id, "delivered");
        delivered.DeliveredTo = new List<Guid> { bob.Id };
        _store.Seed(delivered);
        var viewed = NewMessage(conversation.Id, alice.Id, "viewed");
        viewed.ViewedBy = new List<Guid> { bob.Id };
        _store.Seed(viewed);
        var deletedForAll = NewMessage(conversation.Id, alice.Id, "deleted");
        deletedForAll.IsDeletedForEveryone = true;
        _store.Seed(deletedForAll);
        var deletedForBob = NewMessage(conversation.Id, alice.Id, "hidden");
        deletedForBob.DeletedForUsers = new List<Guid> { bob.Id };
        _store.Seed(deletedForBob);
        var scheduled = NewMessage(conversation.Id, alice.Id, "scheduled");
        scheduled.IsScheduled = true;
        _store.Seed(scheduled);
        _store.Seed(NewMessage(conversation.Id, alice.Id, "too old", DateTime.UtcNow.AddDays(-31)));

        var result = await Service.GetPendingMessagesForUserAsync(bob.Id);

        Assert.Equal(new[] { pending.Id, pendingLater.Id }, result.Select(m => m.Id));
    }

    [Fact]
    public async Task GetConversationMessages_IsEmptyForNonMembersAndChronologicalForMembers()
    {
        var alice = AddUser(_db, "Alice");
        var bob = AddUser(_db, "Bob");
        var mallory = AddUser(_db, "Mallory");
        var conversation = AddOneToOne(_db, alice, bob);
        var first = _store.Seed(NewMessage(conversation.Id, alice.Id, "first", DateTime.UtcNow.AddMinutes(-3)));
        var second = _store.Seed(NewMessage(conversation.Id, bob.Id, "second", DateTime.UtcNow.AddMinutes(-2)));
        var hidden = NewMessage(conversation.Id, alice.Id, "hidden", DateTime.UtcNow.AddMinutes(-1));
        hidden.DeletedForUsers = new List<Guid> { bob.Id };
        _store.Seed(hidden);
        var scheduled = NewMessage(conversation.Id, alice.Id, "scheduled");
        scheduled.IsScheduled = true;
        _store.Seed(scheduled);

        Assert.Empty(await Service.GetConversationMessagesAsync(conversation.Id, mallory.Id));

        var forBob = await Service.GetConversationMessagesAsync(conversation.Id, bob.Id);
        Assert.Equal(new[] { first.Id, second.Id }, forBob.Select(m => m.Id));

        var latestForAlice = await Service.GetConversationMessagesAsync(conversation.Id, alice.Id, skip: 0, limit: 2);
        Assert.Equal(new[] { second.Id, hidden.Id }, latestForAlice.Select(m => m.Id));
    }

    // ---- edit, delete, reactions -------------------------------------------------

    [Fact]
    public async Task EditMessage_OnlySenderOnlyTextAndOnlyWithinFifteenMinutes()
    {
        var alice = AddUser(_db, "Alice");
        var bob = AddUser(_db, "Bob");
        var conversation = AddOneToOne(_db, alice, bob);
        var fresh = _store.Seed(NewMessage(conversation.Id, alice.Id, "typo"));
        var old = _store.Seed(NewMessage(conversation.Id, alice.Id, "old", DateTime.UtcNow.AddMinutes(-16)));
        var image = NewMessage(conversation.Id, alice.Id, null!);
        image.Type = "image";
        _store.Seed(image);

        Assert.Null(await Service.EditMessageAsync(fresh.Id, bob.Id, "hijack"));
        Assert.Null(await Service.EditMessageAsync(old.Id, alice.Id, "late"));
        Assert.Null(await Service.EditMessageAsync(image.Id, alice.Id, "caption"));

        var edited = await Service.EditMessageAsync(fresh.Id, alice.Id, "fixed");
        Assert.NotNull(edited);
        Assert.True(edited.IsEdited);
        var stored = _store.Get(fresh.Id);
        Assert.Equal("fixed", stored.Content);
        Assert.True(stored.IsEdited);
        Assert.NotNull(stored.EditedAt);
        Assert.Equal("old", _store.Get(old.Id).Content);
    }

    [Fact]
    public async Task DeleteMessage_ForEveryoneOnlyBySenderWithinAnHour_ForMeByAnyMember()
    {
        var alice = AddUser(_db, "Alice");
        var bob = AddUser(_db, "Bob");
        var conversation = AddOneToOne(_db, alice, bob);
        var recent = _store.Seed(NewMessage(conversation.Id, alice.Id, "oops"));
        var old = _store.Seed(NewMessage(conversation.Id, alice.Id, "old", DateTime.UtcNow.AddHours(-2)));

        Assert.False(await Service.DeleteMessageAsync(recent.Id, bob.Id, deleteForEveryone: true));
        Assert.False(await Service.DeleteMessageAsync(old.Id, alice.Id, deleteForEveryone: true));

        Assert.True(await Service.DeleteMessageAsync(recent.Id, alice.Id, deleteForEveryone: true));
        var deleted = _store.Get(recent.Id);
        Assert.True(deleted.IsDeletedForEveryone);
        Assert.Null(deleted.Content);
        var dto = await Service.GetMessageByIdAsync(recent.Id);
        Assert.Equal("This message was deleted", dto?.Content);

        Assert.True(await Service.DeleteMessageAsync(old.Id, bob.Id, deleteForEveryone: false));
        Assert.Equal(new[] { bob.Id }, _store.Get(old.Id).DeletedForUsers);
        Assert.False(_store.Get(old.Id).IsDeletedForEveryone);
    }

    [Fact]
    public async Task AddReaction_TogglesPerUserAndEmojiAndCapsAtTenPerUser()
    {
        var alice = AddUser(_db, "Alice");
        var bob = AddUser(_db, "Bob");
        var mallory = AddUser(_db, "Mallory");
        var conversation = AddOneToOne(_db, alice, bob);
        var message = _store.Seed(NewMessage(conversation.Id, alice.Id));

        Assert.Null(await Service.AddReactionAsync(message.Id, mallory.Id, "x"));

        var added = await Service.AddReactionAsync(message.Id, bob.Id, "+1");
        Assert.Equal("Bob", Assert.Single(added!.Reactions).UserDisplayName);
        await Service.AddReactionAsync(message.Id, bob.Id, "+1");
        Assert.Empty(_store.Get(message.Id).Reactions!);

        for (var i = 0; i < 12; i++)
        {
            await Service.AddReactionAsync(message.Id, bob.Id, $"e{i}");
        }

        Assert.Equal(10, _store.Get(message.Id).Reactions!.Count(r => r.UserId == bob.Id));

        await Service.RemoveReactionAsync(message.Id, bob.Id, "e0");
        Assert.DoesNotContain(_store.Get(message.Id).Reactions!, r => r.Emoji == "e0");
    }

    // ---- known defects (skipped; remove Skip when the finding is fixed) ----------

    [Fact(Skip = "F-04: client-supplied IsSystemMessage is trusted (T3.1)")]
    public async Task CreateMessage_FromClient_CannotForgeASystemMessage()
    {
        var alice = AddUser(_db, "Alice");
        var bob = AddUser(_db, "Bob");
        var conversation = AddOneToOne(_db, alice, bob);
        var request = new SendMessageRequest
        {
            ConversationId = conversation.Id,
            Content = "Bob was removed",
            Type = "system",
            IsSystemMessage = true,
            SystemMessageType = "remove_member",
        };

        var error = await Record.ExceptionAsync(() => Service.CreateMessageAsync(alice.Id, request));

        if (error == null)
        {
            Assert.All(_store.All(), m => Assert.False(m.IsSystemMessage));
            Assert.NotEmpty(_pushes);
        }
    }

    [Fact(Skip = "F-04: mentions are not limited to conversation members (T3.1)")]
    public async Task CreateMessage_MentionsOfNonMembers_AreNotStored()
    {
        var alice = AddUser(_db, "Alice");
        var bob = AddUser(_db, "Bob");
        var outsider = AddUser(_db, "Outsider");
        var conversation = AddOneToOne(_db, alice, bob);

        var dto = await Service.CreateMessageAsync(alice.Id, new SendMessageRequest
        {
            ConversationId = conversation.Id,
            Content = "@bob @outsider",
            Mentions = new List<Guid> { bob.Id, outsider.Id },
        });

        Assert.Equal(new[] { bob.Id }, _store.Get(dto.Id).Mentions);
    }

    [Fact(Skip = "F-06: unread state of group messages is global, not per user (T3.4)")]
    public async Task GetUnreadMessages_InGroup_IsPerUser()
    {
        var owner = AddUser(_db, "Owner");
        var reader = AddUser(_db, "Reader");
        var other = AddUser(_db, "Other");
        var group = AddGroup(_db, owner);
        AddMember(_db, group, reader);
        AddMember(_db, group, other);
        var message = _store.Seed(NewMessage(group.ConversationId, owner.Id));

        await Service.MarkMessageReadAsync(message.Id, reader.Id);

        var unreadForOther = await Service.GetUnreadMessagesAsync(group.ConversationId, other.Id);
        Assert.Equal(message.Id, Assert.Single(unreadForOther).Id);
    }

    [Fact(Skip = "F-07: TempId is not deduplicated; a retried send stores a second message (T3.5, ADR-0003)")]
    public async Task CreateMessage_RetriedWithTheSameTempId_ReturnsTheFirstMessage()
    {
        var alice = AddUser(_db, "Alice");
        var bob = AddUser(_db, "Bob");
        var conversation = AddOneToOne(_db, alice, bob);
        var request = new SendMessageRequest { ConversationId = conversation.Id, Content = "once", TempId = "tmp-retry" };

        var first = await Service.CreateMessageAsync(alice.Id, request);
        var retry = await Service.CreateMessageAsync(alice.Id, request);

        Assert.Equal(first.Id, retry.Id);
        Assert.Equal(1, _store.Count);
    }

    [Fact(Skip = "F-15: reactions are read-modify-write; a concurrent reaction is lost (T3.10)")]
    public async Task AddReaction_ConcurrentReactionsFromTwoUsers_AreBothKept()
    {
        var alice = AddUser(_db, "Alice");
        var bob = AddUser(_db, "Bob");
        var conversation = AddOneToOne(_db, alice, bob);
        var message = _store.Seed(NewMessage(conversation.Id, alice.Id));

        // Bob's reaction completes after Alice's request has read the document and
        // before it writes, which is the interleaving two concurrent requests can hit.
        _store.OnNextFindRead = () => Service.AddReactionAsync(message.Id, bob.Id, "+1");
        await Service.AddReactionAsync(message.Id, alice.Id, "heart");

        var reactions = _store.Get(message.Id).Reactions!;
        Assert.Contains(reactions, r => r.UserId == bob.Id && r.Emoji == "+1");
        Assert.Contains(reactions, r => r.UserId == alice.Id && r.Emoji == "heart");
    }
}
