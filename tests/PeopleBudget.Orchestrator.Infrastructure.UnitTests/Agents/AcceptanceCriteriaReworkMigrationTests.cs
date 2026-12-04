using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Agents;

[Collection("mongo")]
public sealed class AcceptanceCriteriaReworkMigrationTests(MongoFixture fixture)
{
  [Fact]
  public async Task ScopePolicyMigrationPublishesHumanChoiceWithoutChangingExecutionOrDuplicatingInstructions()
  {
    var agents = fixture.Reset<BsonDocument>("agents");
    var skills = fixture.Reset<BsonDocument>("skills");
    var templates = fixture.Reset<BsonDocument>("prompt_templates");
    var executions = fixture.Reset<BsonDocument>("executions");
    await agents.InsertOneAsync(new BsonDocument { { "_id", M062_DbScripts.Id() }, { "name", "ExpertDeveloper" }, { "instructions", new BsonArray() } });
    await skills.InsertOneAsync(new BsonDocument { { "_id", M062_DbScripts.Id() }, { "name", "git-pr-open" }, { "content", "Texto personalizado" } });
    await templates.InsertOneAsync(new BsonDocument { { "_id", M062_DbScripts.Id() }, { "name", AgentPromptTemplateNames.AcceptanceCriteriaRework }, { "content", "Template personalizado" } });
    var execution = new BsonDocument { { "_id", M062_DbScripts.Id() }, { "statusName", "Aguardando aprovacao" } };
    await executions.InsertOneAsync(execution);
    var context = Substitute.For<IMongoMigrationContext>();
    context.Database.Returns(fixture.Database);
    var migration = new M099_AcceptanceScopeApproval();
    await migration.UpAsync(context);
    await migration.UpAsync(context);
    var skill = (await skills.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync())["content"].AsString;
    Assert.StartsWith("Texto personalizado", skill);
    Assert.Equal(1, skill.Split("### Aprovacao humana do plan.md e escopo dos CAs").Length - 1);
    Assert.Contains("quatro de cinco", skill);
    Assert.Equal(execution, await executions.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync());
  }

  [Fact]
  public async Task SequenceMigrationPreservesCustomTextAndExecutionHistoryOnReapply()
  {
    var agents = fixture.Reset<BsonDocument>("agents");
    var templates = fixture.Reset<BsonDocument>("prompt_templates");
    var executions = fixture.Reset<BsonDocument>("executions");
    await agents.InsertOneAsync(new BsonDocument { { "_id", M062_DbScripts.Id() }, { "name", "ExpertDeveloper" },
      { "instructions", new BsonArray { new BsonDocument { { "category", M077_ExecutionChecklist.Category }, { "content", "Minha regra" } } } } });
    await templates.InsertOneAsync(new BsonDocument { { "_id", M062_DbScripts.Id() },
      { "name", AgentPromptTemplateNames.AcceptanceCriteriaRework }, { "content", "Meu template" }, { "version", "v1" } });
    var execution = new BsonDocument { { "_id", M062_DbScripts.Id() }, { "statusName", "Aguardando aprovacao" } };
    await executions.InsertOneAsync(execution);
    var context = Substitute.For<IMongoMigrationContext>();
    context.Database.Returns(fixture.Database);
    var migration = new M098_AcceptanceCriteriaSequence();
    await migration.UpAsync(context);
    await migration.UpAsync(context);
    var instruction = (await agents.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync())["instructions"][0]["content"].AsString;
    var template = (await templates.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync())["content"].AsString;
    Assert.StartsWith("Minha regra", instruction);
    Assert.StartsWith("Meu template", template);
    Assert.Contains("succeeded=false", template);
    Assert.Contains("permanece Pending", instruction);
    Assert.Equal(1, template.Split("### Pre-requisitos dos itens 3 a 6 do ExpertDeveloper").Length - 1);
    Assert.Equal(execution, await executions.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync());
  }

  [Fact]
  public async Task PublishesPolicyAndTemplateWithoutOverwritingEditsOrChangingExecutions()
  {
    var agents = fixture.Reset<BsonDocument>("agents");
    var templates = fixture.Reset<BsonDocument>("prompt_templates");
    var executions = fixture.Reset<BsonDocument>("executions");
    await agents.InsertOneAsync(new BsonDocument { { "_id", M062_DbScripts.Id() }, { "name", "ExpertDeveloper" },
      { "instructions", new BsonArray { new BsonDocument { { "category", M077_ExecutionChecklist.Category }, { "content", "Regra personalizada" } } } } });
    var execution = new BsonDocument { { "_id", M062_DbScripts.Id() }, { "statusName", "Aguardando aprovacao" } };
    await executions.InsertOneAsync(execution);
    var context = Substitute.For<IMongoMigrationContext>();
    context.Database.Returns(fixture.Database);
    var migration = new M097_AcceptanceCriteriaRework();
    await migration.UpAsync(context);
    var template = await templates.Find(new BsonDocument("name", AgentPromptTemplateNames.AcceptanceCriteriaRework)).SingleAsync();
    Assert.Equal(BsonBinarySubType.UuidLegacy, template["_id"].AsBsonBinaryData.SubType);
    Assert.Contains("{{PendingCriteria}}", template["content"].AsString);
    await templates.UpdateOneAsync(new BsonDocument("_id", template["_id"]), Builders<BsonDocument>.Update.Set("content", "Template personalizado"));
    await migration.UpAsync(context);
    Assert.Equal("Template personalizado", (await templates.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync())["content"].AsString);
    var content = (await agents.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync())["instructions"][0]["content"].AsString;
    Assert.StartsWith("Regra personalizada", content);
    Assert.Equal(1, content.Split("### Conferencia e retomada dos criterios de aceite").Length - 1);
    Assert.Contains("MESMA", content);
    Assert.Equal(execution, await executions.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync());
  }
}
