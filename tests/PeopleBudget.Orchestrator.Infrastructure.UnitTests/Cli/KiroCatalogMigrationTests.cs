using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

[Collection("mongo")]
public class KiroCatalogMigrationTests(MongoFixture fixture) : IDisposable
{
  private readonly IMongoDatabase _database = fixture.Database.Client.GetDatabase("kiro_catalog_" + Guid.NewGuid().ToString("N"));

  [Fact]
  public async Task Migration_RegistersCsUuidsAndPreservesCustomizedCatalogOnSecondRun()
  {
    var migration = new M100_KiroCliProvider();
    var context = new MongoMigrationContext(_database, new ConfigurationBuilder().Build());
    await migration.UpAsync(context);
    var providers = _database.GetCollection<BsonDocument>("llm_providers");
    var provider = await providers.Find(new BsonDocument("name", "kiro")).SingleAsync();
    Assert.Equal(BsonBinarySubType.UuidLegacy, provider["_id"].AsBsonBinaryData.SubType);
    Assert.True(provider["baseUrl"].IsBsonNull);
    Assert.Equal("auto", provider["models"].AsBsonArray[0]["name"].AsString);
    Assert.Equal(BsonBinarySubType.UuidLegacy, provider["models"].AsBsonArray[0]["_id"].AsBsonBinaryData.SubType);
    await providers.UpdateOneAsync(new BsonDocument("name", "kiro"), Builders<BsonDocument>.Update.Set("displayName", "CUSTOMIZADO"));
    await migration.UpAsync(context);
    Assert.Single(await providers.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync());
    Assert.Equal("CUSTOMIZADO", (await providers.Find(new BsonDocument("name", "kiro")).SingleAsync())["displayName"].AsString);
    var prerequisite = await _database.GetCollection<BsonDocument>("prerequisites").Find(new BsonDocument("key", "cli-kiro")).SingleAsync();
    Assert.Equal("kiro", prerequisite["cliTool"].AsString);
    Assert.Equal(BsonBinarySubType.UuidLegacy, prerequisite["_id"].AsBsonBinaryData.SubType);
  }

  public void Dispose() => _database.Client.DropDatabase(_database.DatabaseNamespace.DatabaseName);
}
