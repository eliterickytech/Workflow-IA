using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

[Collection("mongo")]
public sealed class SyncLessonsMigrationTests(MongoFixture fixture) : IDisposable
{
  private readonly IMongoDatabase _database = fixture.Database.Client.GetDatabase("sync_lessons_" + Guid.NewGuid().ToString("N"));
  [Fact]
  public async Task DisablesMemoryFamilyPreservesDataAndCreatesLessonFamilyWithCsUuidIdempotently()
  {
    var families = _database.GetCollection<BsonDocument>("catalog_families");
    await families.InsertOneAsync(new BsonDocument { { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) }, { "name", "memory" }, { "isActive", true } });
    var memories = _database.GetCollection<BsonDocument>("memories");
    await memories.InsertOneAsync(new BsonDocument { { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) }, { "content", "preservada" } });
    var migration = new M101_SyncLessonsWithoutMemories();
    var context = new MongoMigrationContext(_database, new ConfigurationBuilder().Build());
    await migration.UpAsync(context);
    await migration.UpAsync(context);
    Assert.False((await families.Find(new BsonDocument("name", "memory")).SingleAsync())["isActive"].AsBoolean);
    var lesson = await families.Find(new BsonDocument("name", "lessons-learned")).SingleAsync();
    Assert.Equal(BsonBinarySubType.UuidLegacy, lesson["_id"].AsBsonBinaryData.SubType);
    Assert.Equal("FileToDb", lesson["direction"].AsString);
    Assert.Equal("preservada", (await memories.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync())["content"].AsString);
  }
  public void Dispose() => _database.Client.DropDatabase(_database.DatabaseNamespace.DatabaseName);
}
