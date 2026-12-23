using System.Net;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using MessagingApp.Api.Data;
using MessagingApp.Api.Models;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;
using Moq;

namespace MessagingApp.Tests.Characterization;

// In-memory stand-in for the MongoDB `messages` collection used by MessageService
// (T1.3, finding F-21). Documents are stored as BsonDocuments produced by the real
// driver serializers; filters, updates and sorts built with Builders<Message> are
// rendered by the real driver and evaluated here. Only the operators MessageService
// uses are supported; anything else throws NotSupportedException so a silent
// mismatch with MongoDB semantics cannot hide behind a passing test.
//
// Limits (documented, not hidden): no indexes, no unique constraints except _id and the
// opt-in UniqueClientMessageId, no transactions, no projection. $addToSet and $inc on
// a field holding an explicit BSON null succeed here but fail in MongoDB (not
// reachable today: the list fields are [BsonIgnoreIfNull], ViewCount is an int).
// Sort ties keep insertion order here; MongoDB does not guarantee that. Provider-real
// behaviour belongs to the Testcontainers work in Phase 4 (TEST_STRATEGY section 2).
internal sealed class InMemoryMessageStore
{
    private readonly List<BsonDocument> _documents = new();
    private readonly object _sync = new();
    private readonly IBsonSerializer<Message> _serializer;

    static InMemoryMessageStore()
    {
        // Same registration as Program.cs; idempotent.
        BsonSerializer.TryRegisterSerializer(new GuidSerializer(GuidRepresentation.Standard));
    }

    public InMemoryMessageStore()
    {
        _serializer = BsonSerializer.LookupSerializer<Message>();

        var collection = new Mock<IMongoCollection<Message>>(MockBehavior.Strict);
        collection.SetupGet(c => c.DocumentSerializer).Returns(_serializer);
        collection.SetupGet(c => c.Settings).Returns(new MongoCollectionSettings());
        collection.SetupGet(c => c.CollectionNamespace)
            .Returns(new CollectionNamespace("characterization", "messages"));
        collection
            .Setup(c => c.FindAsync(
                It.IsAny<FilterDefinition<Message>>(),
                It.IsAny<FindOptions<Message, Message>>(),
                It.IsAny<CancellationToken>()))
            .Returns((FilterDefinition<Message> filter, FindOptions<Message, Message>? options, CancellationToken _)
                => FindAsync(filter, options));
        collection
            .Setup(c => c.InsertOneAsync(
                It.IsAny<Message>(),
                It.IsAny<InsertOneOptions>(),
                It.IsAny<CancellationToken>()))
            .Returns((Message message, InsertOneOptions? _, CancellationToken _) =>
            {
                if (FailNextInsert is { } failure)
                {
                    FailNextInsert = null;
                    return Task.FromException(failure);
                }

                Insert(message);
                return Task.CompletedTask;
            });
        collection
            .Setup(c => c.UpdateOneAsync(
                It.IsAny<FilterDefinition<Message>>(),
                It.IsAny<UpdateDefinition<Message>>(),
                It.IsAny<UpdateOptions>(),
                It.IsAny<CancellationToken>()))
            .Returns((FilterDefinition<Message> filter, UpdateDefinition<Message> update, UpdateOptions? _, CancellationToken _)
                => Task.FromResult(Update(filter, update, many: false)));
        collection
            .Setup(c => c.UpdateManyAsync(
                It.IsAny<FilterDefinition<Message>>(),
                It.IsAny<UpdateDefinition<Message>>(),
                It.IsAny<UpdateOptions>(),
                It.IsAny<CancellationToken>()))
            .Returns((FilterDefinition<Message> filter, UpdateDefinition<Message> update, UpdateOptions? _, CancellationToken _)
                => Task.FromResult(Update(filter, update, many: true)));

        Collection = collection.Object;

        var database = new Mock<IMongoDatabase>(MockBehavior.Strict);
        database
            .Setup(d => d.GetCollection<Message>(It.IsAny<string>(), It.IsAny<MongoCollectionSettings>()))
            .Returns(Collection);

        // MongoDbContext only exposes a constructor that builds a MongoClient. Build the
        // instance without running it and give it the fake database instead, so no
        // client, cluster or network socket is ever created.
        Context = (MongoDbContext)RuntimeHelpers.GetUninitializedObject(typeof(MongoDbContext));
        SetField(Context, "_database", database.Object);
        SetField(Context, "_settings", new MongoDbSettings { MessagesCollectionName = "messages" });
    }

    public IMongoCollection<Message> Collection { get; }

    public MongoDbContext Context { get; }

    // Runs once, after the next find has read its documents but before the find
    // returns them. Used to interleave a second writer deterministically (F-15).
    public Func<Task>? OnNextFindRead { get; set; }

    // Behaves like a unique partial index on (senderId, tempId) where tempId is a string (ADR-0003).
    public bool UniqueClientMessageId { get; set; }

    // Thrown by the next insert, before anything is stored.
    public Exception? FailNextInsert { get; set; }

    public int Count
    {
        get
        {
            lock (_sync)
            {
                return _documents.Count;
            }
        }
    }

    public Message Seed(Message message)
    {
        Insert(message);
        return message;
    }

    public Message Get(string id)
        => All().Single(m => m.Id == id);

    public List<Message> All()
    {
        lock (_sync)
        {
            return _documents.Select(Deserialize).ToList();
        }
    }

    private void Insert(Message message)
    {
        if (string.IsNullOrEmpty(message.Id))
        {
            message.Id = ObjectId.GenerateNewId().ToString();
        }

        var document = message.ToBsonDocument(_serializer);
        lock (_sync)
        {
            if (_documents.Any(d => d["_id"].Equals(document["_id"])))
            {
                throw new InvalidOperationException($"Duplicate _id {message.Id}");
            }

            if (UniqueClientMessageId && document["tempId"].IsString
                && _documents.Any(d => d["senderId"] == document["senderId"] && d["tempId"] == document["tempId"]))
            {
                throw DuplicateKey();
            }

            _documents.Add(document);
        }
    }

    // The driver has no public constructor for WriteError.
    private static MongoWriteException DuplicateKey()
    {
        var error = (WriteError)Activator.CreateInstance(
            typeof(WriteError),
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            args: [ServerErrorCategory.DuplicateKey, 11000, "E11000 duplicate key error", null],
            culture: null)!;
        var connection = new ConnectionId(new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017)));
        return new MongoWriteException(connection, error, writeConcernError: null, innerException: null);
    }

    private async Task<IAsyncCursor<Message>> FindAsync(
        FilterDefinition<Message> filter,
        FindOptions<Message, Message>? options)
    {
        if (options?.Projection != null)
        {
            throw new NotSupportedException("Projection is not supported by the fake.");
        }

        var renderedFilter = filter.Render(Args());
        List<BsonDocument> matches;
        lock (_sync)
        {
            matches = _documents.Where(d => BsonFilter.Matches(d, renderedFilter))
                .Select(d => d.DeepClone().AsBsonDocument)
                .ToList();
        }

        if (options?.Sort != null)
        {
            matches = BsonSort.Apply(matches, options.Sort.Render(Args()));
        }

        IEnumerable<BsonDocument> page = matches;
        if (options?.Skip is > 0)
        {
            page = page.Skip(options.Skip.Value);
        }

        if (options?.Limit is { } limit && limit != 0)
        {
            page = page.Take(Math.Abs(limit));
        }

        var result = page.Select(Deserialize).ToList();

        var hook = OnNextFindRead;
        if (hook != null)
        {
            OnNextFindRead = null;
            await hook();
        }

        return new ListCursor(result);
    }

    private UpdateResult Update(FilterDefinition<Message> filter, UpdateDefinition<Message> update, bool many)
    {
        var renderedFilter = filter.Render(Args());
        var renderedUpdate = update.Render(Args()).AsBsonDocument;

        lock (_sync)
        {
            var targets = _documents.Where(d => BsonFilter.Matches(d, renderedFilter)).Take(many ? int.MaxValue : 1).ToList();
            var modified = 0;
            foreach (var target in targets)
            {
                var before = target.DeepClone();
                BsonUpdate.Apply(target, renderedUpdate);
                modified += before.Equals(target) ? 0 : 1;
            }

            return new UpdateResult.Acknowledged(targets.Count, modified, null);
        }
    }

    private RenderArgs<Message> Args() => new(_serializer, BsonSerializer.SerializerRegistry);

    private Message Deserialize(BsonDocument document)
        => BsonSerializer.Deserialize<Message>(document.DeepClone().AsBsonDocument);

    private static void SetField(object target, string name, object value)
    {
        var field = target.GetType().GetField(
            name,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?? throw new InvalidOperationException(
                $"MongoDbContext field {name} not found; the fake needs updating.");
        field.SetValue(target, value);
    }

    private sealed class ListCursor : IAsyncCursor<Message>
    {
        private readonly List<Message> _items;
        private bool _consumed;

        public ListCursor(List<Message> items) => _items = items;

        public IEnumerable<Message> Current { get; private set; } = Array.Empty<Message>();

        public bool MoveNext(CancellationToken cancellationToken = default)
        {
            if (_consumed)
            {
                return false;
            }

            _consumed = true;
            Current = _items;
            return true;
        }

        public Task<bool> MoveNextAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(MoveNext(cancellationToken));

        public void Dispose()
        {
        }
    }
}

internal static class BsonFilter
{
    public static bool Matches(BsonDocument document, BsonDocument filter)
        => filter.Elements.All(element => MatchElement(document, element.Name, element.Value));

    private static bool MatchElement(BsonDocument document, string name, BsonValue condition)
    {
        switch (name)
        {
            case "$and":
                return condition.AsBsonArray.All(f => Matches(document, f.AsBsonDocument));
            case "$or":
                return condition.AsBsonArray.Any(f => Matches(document, f.AsBsonDocument));
            case "$nor":
                return !condition.AsBsonArray.Any(f => Matches(document, f.AsBsonDocument));
        }

        if (name.StartsWith('$'))
        {
            throw new NotSupportedException($"Top-level operator {name} is not supported by the fake.");
        }

        var value = GetPath(document, name);
        if (condition is BsonDocument operators && IsOperatorDocument(operators))
        {
            return MatchOperators(value, operators);
        }

        return EqualsMatch(value, condition);
    }

    private static bool MatchOperators(BsonValue? value, BsonDocument operators)
    {
        foreach (var op in operators.Elements)
        {
            var ok = op.Name switch
            {
                "$eq" => EqualsMatch(value, op.Value),
                "$ne" => !EqualsMatch(value, op.Value),
                "$in" => op.Value.AsBsonArray.Any(v => EqualsMatch(value, v)),
                "$nin" => !op.Value.AsBsonArray.Any(v => EqualsMatch(value, v)),
                "$gt" => Compare(value, op.Value, c => c > 0),
                "$gte" => Compare(value, op.Value, c => c >= 0),
                "$lt" => Compare(value, op.Value, c => c < 0),
                "$lte" => Compare(value, op.Value, c => c <= 0),
                "$exists" => (value != null) == op.Value.ToBoolean(),
                "$type" => value != null && (int)value.BsonType == op.Value.ToInt32(),
                "$not" => op.Value is BsonDocument inner && IsOperatorDocument(inner)
                    ? !MatchOperators(value, inner)
                    : !EqualsMatch(value, op.Value),
                "$regex" => RegexMatch(
                    value,
                    op.Value is BsonRegularExpression regex
                        ? regex
                        : new BsonRegularExpression(
                            op.Value.AsString,
                            operators.TryGetValue("$options", out var options) ? options.AsString : string.Empty)),
                "$options" => true,
                "$elemMatch" => value is BsonArray items
                    && items.OfType<BsonDocument>().Any(item => Matches(item, op.Value.AsBsonDocument)),
                _ => throw new NotSupportedException($"Operator {op.Name} is not supported by the fake.")
            };

            if (!ok)
            {
                return false;
            }
        }

        return true;
    }

    private static bool EqualsMatch(BsonValue? value, BsonValue expected)
    {
        if (expected is BsonRegularExpression regex)
        {
            return RegexMatch(value, regex);
        }

        if (value == null || value.IsBsonNull)
        {
            return expected.IsBsonNull;
        }

        if (value is BsonArray array && expected is not BsonArray)
        {
            return array.Any(item => item.Equals(expected));
        }

        return value.Equals(expected);
    }

    private static bool RegexMatch(BsonValue? value, BsonRegularExpression regex)
    {
        var options = regex.Options.Contains('i') ? RegexOptions.IgnoreCase : RegexOptions.None;
        bool IsMatch(BsonValue v) => v.IsString && Regex.IsMatch(v.AsString, regex.Pattern, options);

        return value switch
        {
            null => false,
            BsonArray array => array.Any(IsMatch),
            _ => IsMatch(value)
        };
    }

    private static bool Compare(BsonValue? value, BsonValue bound, Func<int, bool> accept)
    {
        if (value == null || value.IsBsonNull)
        {
            return false;
        }

        if (value is BsonArray array)
        {
            return array.Any(item => Compare(item, bound, accept));
        }

        if (value.BsonType != bound.BsonType && !(value.IsNumeric && bound.IsNumeric))
        {
            return false;
        }

        return accept(value.CompareTo(bound));
    }

    private static bool IsOperatorDocument(BsonDocument document)
        => document.ElementCount > 0 && document.Elements.All(e => e.Name.StartsWith('$'));

    internal static BsonValue? GetPath(BsonDocument document, string path)
    {
        BsonValue current = document;
        foreach (var part in path.Split('.'))
        {
            if (current is not BsonDocument currentDocument || !currentDocument.TryGetValue(part, out var next))
            {
                return null;
            }

            current = next;
        }

        return current;
    }
}

internal static class BsonUpdate
{
    public static void Apply(BsonDocument document, BsonDocument update)
    {
        foreach (var op in update.Elements)
        {
            foreach (var field in op.Value.AsBsonDocument.Elements)
            {
                if (field.Name.Contains('.'))
                {
                    throw new NotSupportedException($"Dotted update path {field.Name} is not supported by the fake.");
                }

                switch (op.Name)
                {
                    case "$set":
                        document[field.Name] = field.Value;
                        break;
                    case "$inc":
                        document[field.Name] = Add(
                            document.TryGetValue(field.Name, out var current) && !current.IsBsonNull ? current : 0,
                            field.Value);
                        break;
                    case "$addToSet":
                        AddToSet(document, field.Name, field.Value);
                        break;
                    case "$push":
                        if (!document.Contains(field.Name))
                        {
                            document[field.Name] = new BsonArray();
                        }

                        document[field.Name].AsBsonArray.Add(field.Value);
                        break;
                    case "$pull":
                        if (document.TryGetValue(field.Name, out var pulled))
                        {
                            document[field.Name] = new BsonArray(pulled.AsBsonArray.Where(
                                item => !BsonFilter.Matches(item.AsBsonDocument, field.Value.AsBsonDocument)));
                        }

                        break;
                    default:
                        throw new NotSupportedException($"Update operator {op.Name} is not supported by the fake.");
                }
            }
        }
    }

    private static void AddToSet(BsonDocument document, string name, BsonValue value)
    {
        if (!document.TryGetValue(name, out var existing) || existing.IsBsonNull)
        {
            existing = new BsonArray();
            document[name] = existing;
        }

        var array = existing.AsBsonArray;
        var items = value is BsonDocument each && each.Contains("$each")
            ? each["$each"].AsBsonArray.ToList()
            : new List<BsonValue> { value };
        foreach (var item in items.Where(item => !array.Contains(item)))
        {
            array.Add(item);
        }
    }

    private static BsonValue Add(BsonValue current, BsonValue increment)
    {
        if (current.IsInt32 && increment.IsInt32)
        {
            return current.AsInt32 + increment.AsInt32;
        }

        if ((current.IsInt32 || current.IsInt64) && (increment.IsInt32 || increment.IsInt64))
        {
            return current.ToInt64() + increment.ToInt64();
        }

        return current.ToDouble() + increment.ToDouble();
    }
}

internal static class BsonSort
{
    public static List<BsonDocument> Apply(List<BsonDocument> documents, BsonDocument sort)
    {
        IOrderedEnumerable<BsonDocument>? ordered = null;
        foreach (var key in sort.Elements)
        {
            var descending = key.Value.ToInt32() < 0;
            var name = key.Name;
            BsonValue Selector(BsonDocument d) => BsonFilter.GetPath(d, name) ?? BsonNull.Value;

            ordered = ordered == null
                ? descending ? documents.OrderByDescending(Selector) : documents.OrderBy(Selector)
                : descending ? ordered.ThenByDescending(Selector) : ordered.ThenBy(Selector);
        }

        return ordered?.ToList() ?? documents;
    }
}
