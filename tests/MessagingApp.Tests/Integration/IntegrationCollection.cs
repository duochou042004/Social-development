using Xunit;

namespace MessagingApp.Tests.Integration;

// All integration test classes share a single ApiWebApplicationFactory, i.e. one
// boot of the API host. Program.cs performs a process-global MongoDB Guid
// serializer registration (BsonSerializer.RegisterSerializer) that can only run
// once per process; booting two hosts in parallel throws
// "There is already a serializer registered for type Guid". Placing every
// integration class in this collection guarantees they share one host and run
// sequentially, which keeps the suite deterministic as more classes are added.
[CollectionDefinition(Name)]
public class IntegrationCollection : ICollectionFixture<ApiWebApplicationFactory>
{
    public const string Name = "Integration";
}
