using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Agents;

[Collection("mongo")]
public class BlockedDeliveryContractMigrationTests(MongoFixture fixture)
{
  [Fact]
  public async Task ConfiguresOnlyImplementersAndPersistsConditionWithoutWeakeningRequiredField()
  {
    var agents = fixture.Reset<BsonDocument>("agents");
    var templates = fixture.Reset<BsonDocument>("prompt_templates");
    foreach (var name in new[] { "ExpertDeveloper", "FrontendSpecialist", "CodeReviewer" })
    {
      var agent = Agent.Create(name, "", Guid.NewGuid());
      agent.ReplaceFields([new("arquivos_tocados", EAgentFieldType.List, true, [], "Descricao personalizada")], Guid.NewGuid());
      await agents.InsertOneAsync(agent.ToBsonDocument());
    }
    await templates.InsertOneAsync(new BsonDocument { { "name", AgentPromptTemplateNames.CliContractRepair }, { "content", "anterior" }, { "version", "v1" } });
    var context = Substitute.For<IMongoMigrationContext>();
    context.Database.Returns(fixture.Database);
    var migration = new M087_BlockedDeliveryContract();
    await migration.UpAsync(context);
    await migration.UpAsync(context);
    foreach (var document in await agents.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync())
    {
      var agent = BsonSerializer.Deserialize<Agent>(document);
      var field = Assert.Single(agent.Fields);
      Assert.True(field.Required);
      Assert.StartsWith("Descricao personalizada", field.Description);
      if (agent.Name == "CodeReviewer") Assert.Null(field.EmptyAllowedWhen);
      else
      {
        Assert.Equal(new AgentFieldEmptyCondition("entrega_status", "bloqueado", "entrega_pendencia"), field.EmptyAllowedWhen);
        Assert.Equal(1, field.Description.Split("Lista vazia e permitida").Length - 1);
      }
    }
    var template = await templates.Find(new BsonDocument("name", AgentPromptTemplateNames.CliContractRepair)).FirstAsync();
    Assert.Equal("v2", template["version"].AsString);
    Assert.Contains("SOMENTE os campos pendentes", template["content"].AsString);
  }
}
