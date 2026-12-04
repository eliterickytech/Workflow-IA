using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

[Collection("mongo")]
public class AgentPlanPersistenceTests(MongoFixture fixture)
{
  [Fact]
  public void PlansTasksAndIndependentHumanScopeSurviveBsonRoundTripWithCsUuid()
  {
    MongoClassMapRegistration.Register();
    var now = DateTime.UtcNow;
    var checklist = ExecutionChecklist.Create(Guid.NewGuid(), Guid.NewGuid(), "DRH-808", ["Jornada"], now);
    checklist.InitializeAgentPlans([(4, "ExpertDeveloper"), (5, "FrontendSpecialist")], now);
    var run = Guid.NewGuid();
    checklist.BindAgentPlan(4, run, "backend", Guid.NewGuid(), "API", now);
    checklist.SetAgentPlan(4, run, [new("ac-1", ["Implementar endpoint"])], null, now);
    checklist.RequireAcceptanceApproval(now);
    checklist.CheckStage(4, run, "ExpertDeveloper", "acceptance-plan", "Plano conferido", false, now);
    var scope = checklist.CurrentAcceptanceScope(4)!;
    checklist.ApproveAcceptanceScope(scope.Id, Guid.NewGuid(), Guid.NewGuid(), ["ac-1"], now);
    checklist.CheckAgentItem(4, run, "ExpertDeveloper", "task-1", "Teste de contrato aprovado", true, now);
    var bson = checklist.ToBsonDocument();
    Assert.Equal(BsonBinarySubType.UuidLegacy, bson["agentPlans"][0]["stepRunId"].AsBsonBinaryData.SubType);
    var back = BsonSerializer.Deserialize<ExecutionChecklist>(bson);
    Assert.Equal(2, back.AgentPlans.Count);
    Assert.Equal("API", back.AgentPlans[0].SubProjectName);
    Assert.True(back.IsAgentItemChecked(back.AgentPlans[0], "task-1"));
    Assert.NotNull(back.CurrentAcceptanceScope(4)!.ApprovedAt);
    Assert.Null(back.CurrentAcceptanceScope(5));
    Assert.Equal("Implementar endpoint", back.CurrentAcceptanceScope(4)!.Criteria[0].Tasks![0]);
  }

  [Fact]
  public async Task MigrationAssignsFrontendToolsOnce_AndPreservesCustomDataAndExecutionHistory()
  {
    var agents = fixture.Reset<BsonDocument>("agents");
    var tools = fixture.Reset<BsonDocument>("tools");
    var skills = fixture.Reset<BsonDocument>("skills");
    var templates = fixture.Reset<BsonDocument>("prompt_templates");
    var executions = fixture.Reset<BsonDocument>("executions");
    var originalExecution = new BsonDocument { { "_id", M062_DbScripts.Id() }, { "history", "Nao reescrever" } };
    await executions.InsertOneAsync(originalExecution);
    foreach (var name in new[] { "ExpertDeveloper", "FrontendSpecialist", "CodeReviewer", "ProductOwnerFinal" })
      await agents.InsertOneAsync(new BsonDocument { { "_id", M062_DbScripts.Id() }, { "name", name },
        { "instructions", new BsonArray { new BsonDocument { { "category", "personalizado" }, { "content", "Preservar" } } } } });
    foreach (var name in new[] { "checklist_get", "checklist_set_steps", "checklist_check" })
      await tools.InsertOneAsync(new BsonDocument { { "_id", M062_DbScripts.Id() }, { "name", name } });
    await skills.InsertOneAsync(new BsonDocument { { "_id", M062_DbScripts.Id() }, { "name", "git-pr-open" }, { "content", "Customizado" } });
    var context = Substitute.For<IMongoMigrationContext>();
    context.Database.Returns(fixture.Database);
    var migration = new M102_AgentDevelopmentPlans();
    await migration.UpAsync(context);
    var first = await agents.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
    await migration.UpAsync(context);
    var second = await agents.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
    Assert.Equal(first.Select(a => a.ToJson()), second.Select(a => a.ToJson()));
    var frontend = second.Single(a => a["name"] == "FrontendSpecialist");
    Assert.Equal(3, frontend["tools"].AsBsonArray.Count);
    Assert.All(frontend["tools"].AsBsonArray, t => Assert.Equal(BsonBinarySubType.UuidLegacy, t["_id"].AsBsonBinaryData.SubType));
    Assert.Contains(frontend["instructions"].AsBsonArray, i => i["category"] == "personalizado" && i["content"] == "Preservar");
    Assert.Equal(originalExecution, await executions.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync());
    Assert.StartsWith("Customizado", (await skills.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync())["content"].AsString);
  }
}
