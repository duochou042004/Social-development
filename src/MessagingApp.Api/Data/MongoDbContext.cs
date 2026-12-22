using MongoDB.Bson;
using MongoDB.Driver;
using MessagingApp.Api.Models;
using Microsoft.Extensions.Options;

namespace MessagingApp.Api.Data;

public class MongoDbContext
{
    private readonly IMongoDatabase _database;
    private readonly MongoDbSettings _settings;

    public MongoDbContext(IOptions<MongoDbSettings> settings, string connectionString)
    {
        _settings = settings.Value;
        var client = new MongoClient(connectionString);
        _database = client.GetDatabase(_settings.DatabaseName);
    }

    public IMongoCollection<Message> Messages =>
        _database.GetCollection<Message>(_settings.MessagesCollectionName);

    // Lightweight connectivity probe used by the readiness health check.
    public Task PingAsync(CancellationToken cancellationToken = default) =>
        _database.RunCommandAsync((Command<MongoDB.Bson.BsonDocument>)"{ ping: 1 }", cancellationToken: cancellationToken);

    public async Task CreateIndexesAsync(ILogger logger)
    {
        var indexKeys = Builders<Message>.IndexKeys
            .Ascending(m => m.ConversationId)
            .Descending(m => m.CreatedAt);

        var indexModel = new CreateIndexModel<Message>(indexKeys);
        await Messages.Indexes.CreateOneAsync(indexModel);

        // Additional indexes
        var senderIndexKeys = Builders<Message>.IndexKeys.Ascending(m => m.SenderId);
        await Messages.Indexes.CreateOneAsync(new CreateIndexModel<Message>(senderIndexKeys));

        var statusIndexKeys = Builders<Message>.IndexKeys.Ascending(m => m.Status);
        await Messages.Indexes.CreateOneAsync(new CreateIndexModel<Message>(statusIndexKeys));

        var textIndexKeys = Builders<Message>.IndexKeys.Text(m => m.Content);
        await Messages.Indexes.CreateOneAsync(new CreateIndexModel<Message>(textIndexKeys, new CreateIndexOptions { Name = "content_text" }));

        var typeIndexKeys = Builders<Message>.IndexKeys
            .Ascending(m => m.ConversationId)
            .Ascending(m => m.Type)
            .Descending(m => m.CreatedAt);
        await Messages.Indexes.CreateOneAsync(new CreateIndexModel<Message>(typeIndexKeys));

        var groupIndexKeys = Builders<Message>.IndexKeys
            .Ascending(m => m.GroupId)
            .Descending(m => m.CreatedAt);
        await Messages.Indexes.CreateOneAsync(new CreateIndexModel<Message>(groupIndexKeys));

        var pinIndexKeys = Builders<Message>.IndexKeys
            .Ascending(m => m.GroupId)
            .Ascending(m => m.IsPinned)
            .Descending(m => m.CreatedAt);
        await Messages.Indexes.CreateOneAsync(new CreateIndexModel<Message>(pinIndexKeys));

        var mentionIndexKeys = Builders<Message>.IndexKeys.Ascending(m => m.Mentions);
        await Messages.Indexes.CreateOneAsync(new CreateIndexModel<Message>(mentionIndexKeys));

        // One message per sender and client message ID (ADR-0003). Messages without one store null.
        var clientMessageIdKeys = Builders<Message>.IndexKeys
            .Ascending(m => m.SenderId)
            .Ascending(m => m.TempId);
        try
        {
            await Messages.Indexes.CreateOneAsync(new CreateIndexModel<Message>(clientMessageIdKeys, new CreateIndexOptions<Message>
            {
                Name = "senderId_tempId_unique",
                Unique = true,
                PartialFilterExpression = Builders<Message>.Filter.Type(m => m.TempId, BsonType.String)
            }));
        }
        catch (MongoCommandException ex) when (ex.Code == 11000)
        {
            // Old duplicates must not stop the API; sends keep working without the index.
            logger.LogError(
                "The unique index senderId_tempId_unique was not created because stored messages share a sender and tempId. "
                + "Remove the duplicates (docs/runbooks/RELEASE_AND_ROLLBACK.md) and restart; until then a repeated send can be stored twice.");
        }
    }
}
