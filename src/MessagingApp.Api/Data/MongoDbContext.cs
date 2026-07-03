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

    public async Task CreateIndexesAsync()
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
    }
}
