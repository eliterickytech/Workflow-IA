using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Agents;

[Collection("mongo")]
public class ExplicitDeveloperRepositoryTargetMigrationTests(MongoFixture fixture)
{
  [Fact]
  public async Task RemovesOnlyTheGenericDevelopersManagementDefaultAndIsIdempotent()
  {
    var agents = fixture.Reset<BsonDocument>("agents");
    await agents.InsertManyAsync([
      new BsonDocument { { "name", "ExpertDeveloper" }, { "subProjectScope", "Management" }, { "instructions", "Personalizado" } },
      new BsonDocument { { "name", "ExpertDeveloper" }, { "subProjectScope", "Custom" } },
      new BsonDocument { { "name", "FrontendSpecialist" }, { "subProjectScope", "UI" } }
    ]);
    var context = Substitute.For<IMongoMigrationContext>();
    context.Database.Returns(fixture.Database);
    var migration = new M095_ExplicitDeveloperRepositoryTarget();
    await migration.UpAsync(context);
    await migration.UpAsync(context);
    var updated = await agents.Find(new BsonDocument("instructions", "Personalizado")).SingleAsync();
    Assert.True(updated["subProjectScope"].IsBsonNull);
    Assert.Equal("Custom", (await agents.Find(new BsonDocument("subProjectScope", "Custom")).SingleAsync())["subProjectScope"].AsString);
    Assert.Equal("UI", (await agents.Find(new BsonDocument("name", "FrontendSpecialist")).SingleAsync())["subProjectScope"].AsString);
    Assert.Equal(3, await agents.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));
  }
}
