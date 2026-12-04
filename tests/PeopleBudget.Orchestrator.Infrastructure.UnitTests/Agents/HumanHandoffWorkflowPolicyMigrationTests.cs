using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Agents;

[Collection("mongo")]
public class HumanHandoffWorkflowPolicyMigrationTests(MongoFixture fixture)
{
  [Fact]
  public async Task EnablesGraphWorkflowsIdempotentlyWithoutTouchingRunningExecutionsOrHarness()
  {
    var workflows = fixture.Reset<BsonDocument>("workflows");
    var graph = new BsonDocument { { "name", "Backend customizado" }, { "steps", new BsonArray {
      new BsonDocument { { "order", 4 }, { "agentName", "ExpertDeveloper" } },
      new BsonDocument { { "order", 5 }, { "agentName", "CodeReviewer" } } } }, { "custom", "preservar" } };
    var harness = new BsonDocument { { "name", "Harness" }, { "catalogKey", "harness" }, { "steps", new BsonArray() } };
    await workflows.InsertManyAsync([graph, harness]);
    var executionCount = await fixture.Database.GetCollection<BsonDocument>("executions").CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty);
    var context = Substitute.For<IMongoMigrationContext>();
    context.Database.Returns(fixture.Database);
    var migration = new M092_HumanHandoffWorkflowPolicy();
    await migration.UpAsync(context);
    var first = await workflows.Find(new BsonDocument("_id", graph["_id"])).SingleAsync();
    Assert.True(first["humanHandoffsRequired"].AsBoolean);
    Assert.Equal(graph["steps"], first["steps"]);
    Assert.Equal("preservar", first["custom"].AsString);
    await migration.UpAsync(context);
    Assert.Equal(first, await workflows.Find(new BsonDocument("_id", graph["_id"])).SingleAsync());
    Assert.Equal(harness, await workflows.Find(new BsonDocument("_id", harness["_id"])).SingleAsync());
    Assert.Equal(executionCount, await fixture.Database.GetCollection<BsonDocument>("executions").CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));
  }
}
