using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Agents;

[Collection("mongo")]
public class ImplementerBranchDeliveryMigrationTests(MongoFixture fixture) : IDisposable
{
  private readonly IMongoDatabase _database = fixture.Database.Client.GetDatabase("implementer_delivery_" + Guid.NewGuid().ToString("N"));

  [Fact]
  public async Task PortalReceivesDirectGitSkillsAndExplicitRoleWithoutLosingCustomizations()
  {
    var skills = _database.GetCollection<BsonDocument>("skills");
    foreach (var name in ImplementerDeliveryPolicy.SharedSkills.Append("backend-pr-description").Append("frontend-pr-description"))
      await skills.InsertOneAsync(new BsonDocument { { "_id", name }, { "name", name }, { "isActive", true }, { "content", "anterior" } });
    var agents = _database.GetCollection<BsonDocument>("agents");
    foreach (var name in new[] { "ExpertDeveloper", "FrontendSpecialist" })
      await agents.InsertOneAsync(new BsonDocument { { "_id", name }, { "name", name }, { "subProjectScope", "Management" },
        { "sectionData", new BsonDocument { { "papel", "PERSONA CUSTOMIZADA" }, { "tarefa", "1. Implementar\n8. Entrega antiga" } } },
        { "instructions", new BsonArray() }, { "skills", new BsonArray() } });
    var templates = _database.GetCollection<BsonDocument>("prompt_templates");
    await templates.InsertOneAsync(new BsonDocument { { "_id", "preamble" }, { "name", AgentPromptTemplateNames.CliStepPreamble },
      { "version", "v1" }, { "content", "PERSONALIZACAO\n- NAO abra mesa redonda nem delegue outros passos. Delegacao e operacoes de git somente quando atribuidas a este passo e com capacidade disponivel." } });
    var context = new MongoMigrationContext(_database, new ConfigurationBuilder().Build());
    await _database.GetCollection<BsonDocument>("projects").InsertOneAsync(new BsonDocument { { "_id", "project" }, { "tracker", BsonNull.Value }, { "repository", BsonNull.Value } });
    await _database.GetCollection<BsonDocument>("users").InsertOneAsync(new BsonDocument { { "_id", "owner" }, { "projects", new BsonArray {
      new BsonDocument { { "projectId", "project" }, { "settings", new BsonDocument { { "tracker", new BsonDocument("provider", "Jira") }, { "repository", new BsonDocument("provider", "AzureDevOps") } } } }
    } } });
    var migration = new M081_ImplementerBranchAndDelivery();
    await migration.UpAsync(context);
    var first = await agents.Find(FilterDefinition<BsonDocument>.Empty).SortBy(a => a["name"]).ToListAsync();
    foreach (var agent in first)
    {
      Assert.Equal("PERSONA CUSTOMIZADA", agent["sectionData"]["papel"].AsString);
      Assert.Contains("0. Antes de editar", agent["sectionData"]["tarefa"].AsString);
      Assert.Contains("estao autorizados", agent["instructions"].AsBsonArray[0]["content"].AsString);
      Assert.Contains("git-branch-setup", agent["skills"].ToJson());
      Assert.Contains("git-pr-open", agent["skills"].ToJson());
    }
    Assert.Equal("Management", first.Single(a => a["name"] == "ExpertDeveloper")["subProjectScope"].AsString);
    var template = await templates.Find(new BsonDocument("_id", "preamble")).SingleAsync();
    Assert.Contains("PERSONALIZACAO", template["content"].AsString);
    Assert.Contains("preparar/reutilizar", template["content"].AsString);
    var project = await _database.GetCollection<BsonDocument>("projects").Find(new BsonDocument("_id", "project")).SingleAsync();
    Assert.Equal("Jira", project["tracker"].AsString);
    Assert.Equal("AzureDevOps", project["repository"].AsString);
    await migration.UpAsync(context);
    Assert.Equal(first, await agents.Find(FilterDefinition<BsonDocument>.Empty).SortBy(a => a["name"]).ToListAsync());
    Assert.Equal(template, await templates.Find(new BsonDocument("_id", "preamble")).SingleAsync());
  }
  public void Dispose() => _database.Client.DropDatabase(_database.DatabaseNamespace.DatabaseName);

  [Fact]
  public async Task GitGuardTemplatesPermitDirectDeliveryPreserveCustomizationAndAreIdempotent()
  {
    var templates = _database.GetCollection<BsonDocument>("prompt_templates");
    await templates.InsertOneAsync(new BsonDocument { { "_id", "role" }, { "name", "_shared/templates/hooks/branch_name_guard/role-block.md" },
      { "version", "v4" }, { "content", "PERSONALIZACAO\nQuem prepara os repositorios da atividade e o {{OWNER}}, na etapa de arquitetura.\nA branch '{{ISSUE}}' ja deve existir aqui: use 'git checkout {{ISSUE}}' para entrar nela." } });
    await templates.InsertOneAsync(new BsonDocument { { "_id", "pr" }, { "name", M069_DeliveryCoverageGateTemplates.TemplateName("line-no-pr") },
      { "version", "v2" }, { "content", "PERSONALIZACAO: abra o PR pelo DevopsEngineer (skill git-pr-open)." } });
    var migration = new M082_ImplementerGitGuardMessages();
    var context = new MongoMigrationContext(_database, new ConfigurationBuilder().Build());
    await migration.UpAsync(context);
    var first = await templates.Find(FilterDefinition<BsonDocument>.Empty).SortBy(t => t["name"]).ToListAsync();
    Assert.All(first, t => Assert.Contains("PERSONALIZACAO", t["content"].AsString));
    Assert.DoesNotContain("na etapa de arquitetura", first.Single(t => t["_id"] == "role")["content"].AsString);
    Assert.Contains("proprio implementador", first.Single(t => t["_id"] == "pr")["content"].AsString);
    await migration.UpAsync(context);
    Assert.Equal(first, await templates.Find(FilterDefinition<BsonDocument>.Empty).SortBy(t => t["name"]).ToListAsync());
  }
}
