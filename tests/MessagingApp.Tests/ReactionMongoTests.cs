using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;
using Moq;
using Xunit;
using static MessagingApp.Tests.Characterization.CharacterizationData;

namespace MessagingApp.Tests;

// F-15 / T3.10 on a real MongoDB: reactions at the same moment do not overwrite each other.
public class ReactionMongoTests
{
    // Same registration as Program.cs; it must come before the first use of the driver in this process.
    static ReactionMongoTests()
        => BsonSerializer.TryRegisterSerializer(new GuidSerializer(GuidRepresentation.Standard));

    [MongoFact]
    public async Task ReactionsAtTheSameMoment_AreAllKept()
    {
        var databaseName = $"test_{Guid.NewGuid():N}";
        var mongo = new MongoDbContext(
            Options.Create(new MongoDbSettings { DatabaseName = databaseName, MessagesCollectionName = "messages" }),
            MongoFactAttribute.ConnectionString!);
        try
        {
            var options = new DbContextOptionsBuilder<MessagingDbContext>().UseInMemoryDatabase(databaseName).Options;
            await using var seed = new MessagingDbContext(options);
            var owner = AddUser(seed, "Owner");
            var group = AddGroup(seed, owner);
            var users = Enumerable.Range(0, 20).Select(i => AddUser(seed, $"User {i}")).ToList();
            users.ForEach(user => AddMember(seed, group, user));
            var message = NewMessage(group.ConversationId, owner.Id);
            await mongo.Messages.InsertOneAsync(message);
            // Old messages have no reactions field.
            await mongo.Messages.UpdateOneAsync(m => m.Id == message.Id, Builders<Message>.Update.Unset(m => m.Reactions));

            async Task RunAsync(Func<MessageService, Task> action) => await Task.Run(async () =>
            {
                await using var db = new MessagingDbContext(options);
                await action(new MessageService(mongo, db, Mock.Of<IPushNotificationService>(), NullLogger<MessageService>.Instance));
            });
            async Task<List<MessageReaction>> StoredAsync()
                => (await mongo.Messages.Find(m => m.Id == message.Id).SingleAsync()).Reactions ?? [];

            await Task.WhenAll(users.Select(user => RunAsync(s => s.AddReactionAsync(message.Id, user.Id, "+1"))));
            Assert.Equal(users.Select(u => u.Id).Order(), (await StoredAsync()).Select(r => r.UserId).Order());

            // Half take theirs back while the other half add a second one.
            await Task.WhenAll(users.Select((user, i) => RunAsync(s => i % 2 == 0
                ? s.RemoveReactionAsync(message.Id, user.Id, "+1")
                : s.AddReactionAsync(message.Id, user.Id, "heart"))));
            var stored = await StoredAsync();
            Assert.Equal((10, 10), (stored.Count(r => r.Emoji == "+1"), stored.Count(r => r.Emoji == "heart")));

            // The same reaction twice is a toggle.
            await RunAsync(s => s.AddReactionAsync(message.Id, users[0].Id, "+1"));
            await RunAsync(s => s.AddReactionAsync(message.Id, users[0].Id, "+1"));
            Assert.DoesNotContain(await StoredAsync(), r => r.UserId == users[0].Id);
        }
        finally
        {
            // Only the database this test created.
            await mongo.Messages.Database.Client.DropDatabaseAsync(databaseName);
        }
    }
}
