using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Agents;

[Collection("mongo")]
public class DeliveryEvidenceMigrationTests(MongoFixture fixture) : IDisposable
{
  private readonly IMongoDatabase _db = fixture.Database.Client.GetDatabase("delivery_evidence_" + Guid.NewGuid().ToString("N"));

  [Fact]
  public async Task BasicPlanGetsCurrentReviewAndBoundedAdjustmentWithoutChangingHistoricalExecutions()
  {
    var agents = _db.GetCollection<BsonDocument>("agents");
    foreach (var name in new[] { "ExpertDeveloper", "FrontendSpecialist", "CodeReviewer", "ProductOwnerFinal" })
      await agents.InsertOneAsync(new BsonDocument { { "_id", name }, { "name", name }, { "isActive", true }, { "fields", new BsonArray() }, { "instructions", new BsonArray() }, { "custom", "preservar" } });
    await agents.UpdateOneAsync(new BsonDocument("name", "CodeReviewer"), new BsonDocument("$set", new BsonDocument {
      { "sectionData", new BsonDocument("criterios", "- [ ] Testes e Sonar com evidencia obrigatoria") },
      { "instructions", new BsonArray { new BsonDocument { { "category", "guardrails" }, { "content", "- Gate Sonar reprovado, BUG/VULNERABILITY BLOCKER/CRITICAL: REPROVADO." } } } }
    }));
    await _db.GetCollection<BsonDocument>("skills").InsertOneAsync(new BsonDocument { { "_id", "review-skill" }, { "name", "code-review-quality-gate" },
      { "content", "Preserve o gate tecnico: consultar SonarQube via ferramentas. Sonar indisponivel impede aprovacao.\nRESTO PERSONALIZADO" }, { "description", "Revisao incluindo o gate do SonarQube" } });
    await _db.GetCollection<BsonDocument>("mcp_servers").InsertOneAsync(new BsonDocument { { "_id", "sonar" }, { "name", "sonarqube" }, { "isActive", false } });
    var workflows = _db.GetCollection<BsonDocument>("workflows");
    await workflows.InsertOneAsync(new BsonDocument { { "_id", "basic" }, { "steps", new BsonArray {
      new BsonDocument { { "_id", "dev" }, { "order", 4 }, { "agentName", "ExpertDeveloper" }, { "nextStepIdOnSuccess", "po" }, { "routes", BsonNull.Value } },
      new BsonDocument { { "_id", "po" }, { "order", 5 }, { "agentName", "ProductOwnerFinal" }, { "routes", BsonNull.Value } }
    } } });
    var historic = new BsonDocument { { "_id", "old" }, { "workflowId", "basic" }, { "statusName", "Concluida" }, { "finalVerdict", BsonNull.Value } };
    await _db.GetCollection<BsonDocument>("executions").InsertOneAsync(historic);
    var migration = new M083_DeliveryEvidenceAndVerdicts();
    var context = new MongoMigrationContext(_db, new ConfigurationBuilder().Build());
    await migration.UpAsync(context);
    var workflow = await workflows.Find(new BsonDocument("_id", "basic")).SingleAsync();
    var steps = workflow["steps"].AsBsonArray;
    Assert.Equal(new[] { "ExpertDeveloper", "CodeReviewer", "ProductOwnerFinal" }, steps.Select(s => s["agentName"].AsString));
    Assert.Equal(steps[1]["_id"], steps[0]["nextStepIdOnSuccess"]);
    Assert.Equal("Adjust", steps[1]["routes"].AsBsonArray.Last()["verdict"].AsString);
    Assert.Equal(3, steps[2]["routes"].AsBsonArray.Last()["maxIterations"].ToInt32());
    var records = await agents.Find(FilterDefinition<BsonDocument>.Empty).SortBy(a => a["name"]).ToListAsync();
    Assert.All(records, a => Assert.Equal("preservar", a["custom"].AsString));
    Assert.Contains("repository_path", records.Single(a => a["name"] == "ExpertDeveloper")["fields"].ToJson());
    Assert.Contains("SonarQube opcional", records.Single(a => a["name"] == "CodeReviewer")["sectionData"]["criterios"].AsString);
    var skill = await _db.GetCollection<BsonDocument>("skills").Find(new BsonDocument("_id", "review-skill")).SingleAsync();
    Assert.Contains("SonarQube e opcional", skill["content"].AsString);
    Assert.Contains("RESTO PERSONALIZADO", skill["content"].AsString);
    Assert.DoesNotContain("indisponivel impede aprovacao", skill["content"].AsString);
    Assert.False((await _db.GetCollection<BsonDocument>("mcp_servers").Find(new BsonDocument("_id", "sonar")).SingleAsync())["isActive"].AsBoolean);
    await migration.UpAsync(context);
    Assert.Equal(workflow, await workflows.Find(new BsonDocument("_id", "basic")).SingleAsync());
    Assert.Equal(records, await agents.Find(FilterDefinition<BsonDocument>.Empty).SortBy(a => a["name"]).ToListAsync());
    Assert.Equal(historic, await _db.GetCollection<BsonDocument>("executions").Find(new BsonDocument("_id", "old")).SingleAsync());
  }

  public void Dispose() => _db.Client.DropDatabase(_db.DatabaseNamespace.DatabaseName);
}
