using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Mcp;

[Collection("mongo")]
public sealed class NativeConnectorMigrationTests(MongoFixture fixture) : IDisposable
{
  private readonly IMongoDatabase _db = fixture.Database.Client.GetDatabase("native_mcp_" + Guid.NewGuid().ToString("N"));
  public void Dispose() => _db.Client.DropDatabase(_db.DatabaseNamespace.DatabaseName);

  [Fact]
  public async Task MigrationRecoversInterruptedCatalogUpdateAndIsIdempotent()
  {
    var id = new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);
    var server = M104_NativeMafHttpConnectors.Convert(new BsonDocument { { "_id", id }, { "name", "azure-devops" }, { "command", "npx" }, { "isActive", true } });
    var servers = _db.GetCollection<BsonDocument>("mcp_servers");
    await servers.InsertOneAsync(server); // Simula interrupcao apos substituir servidor, antes de tools.
    var personal = new BsonDocument { { "_id", id }, { "mcpServerId", id }, { "apiTokenEncrypted", "cipher-text-preserved" } };
    var users = _db.GetCollection<BsonDocument>("users"); await users.InsertOneAsync(personal);
    var context = new MongoMigrationContext(_db, new ConfigurationBuilder().Build());
    var migration = new M104_NativeMafHttpConnectors();
    await migration.UpAsync(context);
    var first = await servers.Find(new BsonDocument("_id", id)).SingleAsync();
    var tools = await _db.GetCollection<BsonDocument>("tools").Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
    Assert.NotEmpty(tools);
    Assert.All(tools, tool => Assert.Equal(BsonBinarySubType.UuidLegacy, tool["_id"].AsBsonBinaryData.SubType));
    await migration.UpAsync(context);
    Assert.Equal(first, await servers.Find(new BsonDocument("_id", id)).SingleAsync());
    Assert.Equal(tools.Count, await _db.GetCollection<BsonDocument>("tools").CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));
    Assert.Equal(personal, await users.Find(new BsonDocument("_id", id)).SingleAsync());
  }
}
