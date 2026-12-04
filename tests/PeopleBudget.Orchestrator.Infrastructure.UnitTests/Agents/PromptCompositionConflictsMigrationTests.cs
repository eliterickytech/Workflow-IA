using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Agents;

[Collection("mongo")]
public class PromptCompositionConflictsMigrationTests(MongoFixture fixture) : IDisposable
{
  [Fact]
  public async Task CliPreambleMigrationCreatesTemplateOnceAndPreservesPortalEdits()
  {
    var context = new MongoMigrationContext(_database, new ConfigurationBuilder().Build());
    var migration = new M079_CliStepPreambleTemplate();
    var templates = _database.GetCollection<BsonDocument>("prompt_templates");
    await migration.UpAsync(context);
    var first = await templates.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync();
    Assert.Contains("{{WorkflowName}}", first["content"].AsString);
    await templates.UpdateOneAsync(new BsonDocument("_id", first["_id"]), Builders<BsonDocument>.Update.Set("content", "EDITADO NO PORTAL"));
    await migration.UpAsync(context);
    var second = await templates.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync();
    Assert.Equal("EDITADO NO PORTAL", second["content"].AsString);
    Assert.Equal(first["createdAt"], second["createdAt"]);
  }

  private readonly IMongoDatabase _database = fixture.Database.Client.GetDatabase("prompt_conflicts_" + Guid.NewGuid().ToString("N"));

  [Fact]
  public async Task ExistingCatalogIsCorrectedWithoutLosingCustomSectionsAndSecondRunDoesNothing()
  {
    var agents = _database.GetCollection<BsonDocument>("agents");
    await agents.InsertOneAsync(new BsonDocument
    {
      { "_id", "backend" }, { "name", "ExpertDeveloper" },
      { "sectionData", new BsonDocument
        {
          { "papel", "PERSONA CUSTOMIZADA" },
          { "handoff", "Governado pelo workflow: se o passo tiver gate (RequiresApproval), PARE antes do handoff e aguarde. Sem gate, siga apos os #criterios." }
        }
      },
      { "instructions", new BsonArray { new BsonDocument { { "category", "guardrails" }, { "content", "RESTRICAO CUSTOMIZADA" }, { "order", 3 } } } }
    });
    var templates = _database.GetCollection<BsonDocument>("prompt_templates");
    const string name = "_shared/templates/agents/result/devops-engineer.operations-report.md";
    await templates.InsertOneAsync(new BsonDocument
    {
      { "_id", "ops" }, { "name", name }, { "version", "v8" },
      { "content", "# Relatorio de Operacoes\n| Branch de atividade nasce de master | {conforme/desvio} |\nPERSONALIZACAO" }
    });
    var context = new MongoMigrationContext(_database, new ConfigurationBuilder().Build());
    var migration = new M078_PromptCompositionConflicts();

    await migration.UpAsync(context);
    var agent = await agents.Find(new BsonDocument("_id", "backend")).SingleAsync();
    var template = await templates.Find(new BsonDocument("_id", "ops")).SingleAsync();
    Assert.Equal("PERSONA CUSTOMIZADA", agent["sectionData"]["papel"].AsString);
    Assert.Contains("O runtime avalia", agent["sectionData"]["handoff"].AsString);
    Assert.Contains("RESTRICAO CUSTOMIZADA", agent.ToJson());
    Assert.Equal(4, agent["instructions"].AsBsonArray.Count);
    Assert.Contains("efetivamente disponivel", agent.ToJson());
    Assert.DoesNotContain("nasce de master", template["content"].AsString);
    Assert.Contains("PERSONALIZACAO", template["content"].AsString);
    Assert.Contains("Quando houver bloqueio", template["content"].AsString);
    Assert.Equal("v9", template["version"].AsString);
    Assert.Equal(18, await templates.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));

    await migration.UpAsync(context);
    Assert.Equal(agent, await agents.Find(new BsonDocument("_id", "backend")).SingleAsync());
    Assert.Equal(template, await templates.Find(new BsonDocument("_id", "ops")).SingleAsync());
    Assert.Equal(18, await templates.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));
  }

  [Fact]
  public void ConditionalSectionsAndTemplateReferencesAreConsistent()
  {
    var text = PromptConflictPolicy.Rewrite("manter todas as secoes e a ordem; secao sem dado confirmado fica \"(a definir)\", nunca inventada. ../prompt/expert-developer.instructions.md");
    Assert.Contains("secoes condicionais", text);
    Assert.DoesNotContain("../prompt/", text);
    Assert.Equal(text, PromptConflictPolicy.Rewrite(text));
    Assert.Contains("Omita a secao", SeedResources.ReadResourceText("agent-template:result/systems-architect.technical-refinement.md"));
  }

  public void Dispose() => _database.Client.DropDatabase(_database.DatabaseNamespace.DatabaseName);
}
