using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Agents;

[Collection("mongo")]
public class StageChecklistMigrationTests(MongoFixture fixture)
{
  [Fact]
  public async Task ItemOutcomesMigrationPreservesCustomRulesAndDoesNotInventResults()
  {
    var agents = fixture.Reset<BsonDocument>("agents");
    fixture.Reset<BsonDocument>("tools");
    foreach (var name in new[] { "ExpertDeveloper", "CodeReviewer", "ProductOwnerFinal" })
      await agents.InsertOneAsync(new BsonDocument { { "name", name }, { "instructions", new BsonArray {
        new BsonDocument { { "category", M077_ExecutionChecklist.Category }, { "content", "Regra personalizada de aprovacao humana." } } } } });
    var context = Substitute.For<IMongoMigrationContext>();
    context.Database.Returns(fixture.Database);
    var migration = new M091_ChecklistItemOutcomes();
    var checklists = fixture.Database.GetCollection<BsonDocument>("execution_checklists");
    var checklistCount = await checklists.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty);
    await migration.UpAsync(context);
    var first = await agents.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
    await migration.UpAsync(context);
    var second = await agents.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
    Assert.Equal(first, second);
    foreach (var agent in second)
    {
      var instruction = Assert.Single(agent["instructions"].AsBsonArray).AsBsonDocument["content"].AsString;
      Assert.Contains("Regra personalizada", instruction);
      Assert.Contains("succeeded=false", instruction);
      Assert.Contains("Todo item inicia Pending", instruction);
    }
    Assert.Equal(checklistCount, await checklists.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));
  }

  [Fact]
  public async Task GivesEachRoleChecklistToolsWithoutDuplicatingInstructionsOrReplacingOtherRules()
  {
    var agents = fixture.Reset<BsonDocument>("agents");
    var tools = fixture.Reset<BsonDocument>("tools");
    foreach (var name in new[] { "checklist_get", "checklist_check", "checklist_set_steps" })
      await tools.InsertOneAsync(new BsonDocument { { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) }, { "name", name } });
    foreach (var name in new[] { "ExpertDeveloper", "CodeReviewer", "ProductOwnerFinal" })
      await agents.InsertOneAsync(new BsonDocument { { "name", name }, { "instructions", new BsonArray {
        new BsonDocument { { "category", "custom" }, { "content", "Preservar" } } } } });
    var context = Substitute.For<IMongoMigrationContext>();
    context.Database.Returns(fixture.Database);
    var migration = new M085_StageChecklists();
    await migration.UpAsync(context);
    await migration.UpAsync(context);
    foreach (var agent in await agents.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync())
    {
      var instructions = agent["instructions"].AsBsonArray.OfType<BsonDocument>().ToList();
      Assert.Equal("Preservar", instructions.Single(i => i["category"] == "custom")["content"].AsString);
      Assert.Contains("stepRunId", instructions.Single(i => i["category"] == M077_ExecutionChecklist.Category)["content"].AsString);
      Assert.Equal(agent["name"] == "ExpertDeveloper" ? 3 : 2, agent["tools"].AsBsonArray.Count);
    }
  }
}
