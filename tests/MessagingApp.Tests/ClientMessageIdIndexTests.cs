using MessagingApp.Api.Data;
using MessagingApp.Api.DTOs;
using MessagingApp.Api.Models;
using MessagingApp.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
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

// Runs only against a real MongoDB named by MESSAGING_TEST_MONGO (the CI backend job sets
// it to its service container); reported as skipped elsewhere.
public sealed class MongoFactAttribute : FactAttribute
{
    public static string? ConnectionString => Environment.GetEnvironmentVariable("MESSAGING_TEST_MONGO");

    public MongoFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            Skip = "Needs MongoDB: set MESSAGING_TEST_MONGO (connection string).";
        }
    }
}

// F-07 / T3.5 / ADR-0003 point 2: the database itself allows one message per sender and client message ID.
public class ClientMessageIdIndexTests : IAsyncLifetime
{
    private const string IndexName = "senderId_tempId_unique";
    private readonly string _databaseName = $"test_{Guid.NewGuid():N}";
    private readonly Mock<ILogger> _logger = new();
    private MongoDbContext _mongo = null!;

    // Same registration as Program.cs; it must come before the first use of the driver in this process.
    static ClientMessageIdIndexTests()
        => BsonSerializer.TryRegisterSerializer(new GuidSerializer(GuidRepresentation.Standard));

    public Task InitializeAsync()
    {
        if (MongoFactAttribute.ConnectionString is { Length: > 0 } connectionString)
        {
            var settings = Options.Create(new MongoDbSettings { DatabaseName = _databaseName, MessagesCollectionName = "messages" });
            _mongo = new MongoDbContext(settings, connectionString);
        }

        return Task.CompletedTask;
    }

    // Only the database this test created.
    public Task DisposeAsync()
        => _mongo == null ? Task.CompletedTask : _mongo.Messages.Database.Client.DropDatabaseAsync(_databaseName);

    private static Message Stored(Guid senderId, string? clientMessageId)
        => new() { SenderId = senderId, ConversationId = Guid.NewGuid(), Content = "hi", TempId = clientMessageId };

    private async Task<List<string>> IndexNamesAsync()
        => (await (await _mongo.Messages.Indexes.ListAsync()).ToListAsync()).Select(i => i["name"].AsString).ToList();

    private void VerifyErrors(Times times) => _logger.Verify(l => l.Log(
        LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsAny<Exception?>(),
        It.IsAny<Func<It.IsAnyType, Exception?, string>>()), times);

    [MongoFact]
    public async Task Index_RefusesOnlyARepeatedKeyOfTheSameSender()
    {
        await _mongo.CreateIndexesAsync(_logger.Object);
        await _mongo.CreateIndexesAsync(_logger.Object);
        var sender = Guid.NewGuid();

        await _mongo.Messages.InsertManyAsync(
            [Stored(sender, "key"), Stored(sender, "other"), Stored(Guid.NewGuid(), "key"), Stored(sender, null), Stored(sender, null)]);
        var error = await Assert.ThrowsAsync<MongoWriteException>(() => _mongo.Messages.InsertOneAsync(Stored(sender, "key")));

        Assert.Equal(ServerErrorCategory.DuplicateKey, error.WriteError.Category);
        VerifyErrors(Times.Never());
    }

    [MongoFact]
    public async Task ExistingDuplicates_AreLoggedAndDoNotStopTheStartup()
    {
        var sender = Guid.NewGuid();
        var duplicate = Stored(sender, "key");
        await _mongo.Messages.InsertManyAsync([Stored(sender, "key"), duplicate]);

        await _mongo.CreateIndexesAsync(_logger.Object);

        VerifyErrors(Times.Once());
        var names = await IndexNamesAsync();
        Assert.DoesNotContain(IndexName, names);
        Assert.Contains("content_text", names);
        Assert.Equal(2, await _mongo.Messages.CountDocumentsAsync(FilterDefinition<Message>.Empty));

        // Once the duplicate is gone, the next start creates the index.
        await _mongo.Messages.DeleteOneAsync(m => m.Id == duplicate.Id);
        await _mongo.CreateIndexesAsync(_logger.Object);
        Assert.Contains(IndexName, await IndexNamesAsync());
    }

    [MongoFact]
    public async Task AttemptsAtTheSameMoment_StoreOneMessage_AndTheLookupUsesTheIndex()
    {
        await _mongo.CreateIndexesAsync(_logger.Object);
        var options = new DbContextOptionsBuilder<MessagingDbContext>().UseInMemoryDatabase(_databaseName).Options;
        await using var seed = new MessagingDbContext(options);
        var alice = AddUser(seed, "Alice");
        var conversationId = AddOneToOne(seed, alice, AddUser(seed, "Bob")).Id;

        // Enough other messages of this sender for MongoDB to prefer the index that fits the lookup.
        await _mongo.Messages.InsertManyAsync(Enumerable.Range(0, 200).Select(i => Stored(alice.Id, $"other-{i}")));

        var attempts = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => Task.Run(async () =>
        {
            await using var db = new MessagingDbContext(options);
            var service = new MessageService(_mongo, db, Mock.Of<IPushNotificationService>(), NullLogger<MessageService>.Instance);
            return await service.CreateMessageAsync(
                alice.Id, new SendMessageRequest { ConversationId = conversationId, Content = "hi", TempId = "key" });
        })));

        Assert.Single(attempts.Select(a => a.Id).Distinct());
        Assert.Equal(1, await _mongo.Messages.CountDocumentsAsync(m => m.TempId == "key"));

        var stats = await _mongo.Messages
            .Aggregate<BsonDocument>(new[] { new BsonDocument("$indexStats", new BsonDocument()) })
            .ToListAsync();
        Assert.True(stats.Single(s => s["name"] == IndexName)["accesses"]["ops"].ToInt64() > 0);
    }
}
