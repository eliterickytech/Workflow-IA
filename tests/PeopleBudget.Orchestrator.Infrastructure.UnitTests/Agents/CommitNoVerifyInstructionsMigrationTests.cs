using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Agents;

[Collection("mongo")]
public class CommitNoVerifyInstructionsMigrationTests(MongoFixture fixture) : IDisposable
{
  private readonly IMongoDatabase _database = fixture.Database.Client.GetDatabase("commit_policy_" + Guid.NewGuid().ToString("N"));

  [Fact]
  public async Task UpdatesCommittersAndCustomizationsAcrossScopesWithoutDuplicatingPolicy()
  {
    var agents = _database.GetCollection<BsonDocument>("agents");
    foreach (var name in CommitNoVerifyPolicy.CommitterAgents)
      await agents.InsertOneAsync(new BsonDocument { { "_id", name }, { "name", name }, { "isActive", name != "DeliveryEngineer" },
        { "projectId", "project-custom" }, { "version", new BsonDocument { { "patch", 7 } } },
        { "sectionData", new BsonDocument("tarefa", "PERSONALIZACAO: git commit -m \"mensagem\"") },
        { "instructions", new BsonArray { new BsonDocument { { "category", "guardrails" },
          { "content", "Preservar as regras do projeto. " + CommitNoVerifyPolicy.LegacyProhibition } } } } });
    var reader = new BsonDocument { { "_id", "reader" }, { "name", "ReadOnlyAgent" }, { "instructions", new BsonArray {
      new BsonDocument { { "category", "review" }, { "content", "Conferir o hash do commit; nao commitar." } } } } };
    await agents.InsertOneAsync(reader);
    var skills = _database.GetCollection<BsonDocument>("skills");
    foreach (var name in CommitNoVerifyPolicy.DeliverySkills.Append("custom-commit"))
      await skills.InsertOneAsync(new BsonDocument { { "_id", name }, { "name", name }, { "projectId", "custom" },
        { "requires", new BsonArray { "repository:azuredevops" } }, { "content", "CUSTOMIZACAO\ngit commit -m \"minha entrega\"" } });
    var templates = _database.GetCollection<BsonDocument>("prompt_templates");
    await templates.InsertOneAsync(new BsonDocument { { "_id", "preamble" }, { "name", AgentPromptTemplateNames.CliStepPreamble },
      { "content", "CONTRATO CUSTOMIZADO" }, { "version", "v3" }, { "projectId", "custom" } });
    await templates.InsertOneAsync(new BsonDocument { { "_id", "shared" }, { "name", "_shared/templates/agents/guardrails/_shared.guardrails.md" },
      { "content", "GUARDRAILS CUSTOMIZADOS" }, { "version", "v5" } });
    await _database.GetCollection<BsonDocument>("shared_instructions").InsertOneAsync(new BsonDocument { { "_id", "global" },
      { "category", "global-guardrails" }, { "content", "GLOBAL CUSTOMIZADO" } });
    await _database.GetCollection<BsonDocument>("catalog_files").InsertOneAsync(new BsonDocument { { "_id", "catalog" },
      { "name", "_shared/guardrails/global.guardrails.md" }, { "content", "ESPELHO CUSTOMIZADO" } });

    var migration = new M088_CommitNoVerifyInstructions();
    var context = new MongoMigrationContext(_database, new ConfigurationBuilder().Build());
    await migration.UpAsync(context);
    foreach (var agent in await agents.Find(Builders<BsonDocument>.Filter.Ne("_id", "reader")).ToListAsync())
    {
      Assert.Equal("project-custom", agent["projectId"].AsString);
      Assert.Equal(8, agent["version"]["patch"].ToInt32());
      Assert.Contains("git commit -n -m", agent["sectionData"]["tarefa"].AsString);
      var rules = agent["instructions"].AsBsonArray.Single()["content"].AsString;
      Assert.Contains("Preservar as regras", rules);
      Assert.Contains(CommitNoVerifyPolicy.Instruction, rules);
      Assert.DoesNotContain(CommitNoVerifyPolicy.LegacyProhibition, rules);
    }
    Assert.Equal(reader, await agents.Find(new BsonDocument("_id", "reader")).SingleAsync());
    Assert.False((await agents.Find(new BsonDocument("_id", "DeliveryEngineer")).SingleAsync())["isActive"].AsBoolean);
    foreach (var skill in await skills.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync())
    {
      Assert.Contains("CUSTOMIZACAO", skill["content"].AsString);
      Assert.Contains("git commit -n -m", skill["content"].AsString);
      Assert.Contains(CommitNoVerifyPolicy.Instruction, skill["content"].AsString);
      Assert.Equal("custom", skill["projectId"].AsString);
      Assert.Equal("repository:azuredevops", skill["requires"][0].AsString);
    }
    foreach (var collection in new[] { "agents", "skills", "prompt_templates", "shared_instructions", "catalog_files" })
    {
      var before = await _database.GetCollection<BsonDocument>(collection).Find(FilterDefinition<BsonDocument>.Empty).SortBy(d => d["_id"]).ToListAsync();
      await migration.UpAsync(context);
      Assert.Equal(before, await _database.GetCollection<BsonDocument>(collection).Find(FilterDefinition<BsonDocument>.Empty).SortBy(d => d["_id"]).ToListAsync());
    }
    Assert.Contains("CONTRATO CUSTOMIZADO", (await templates.Find(new BsonDocument("_id", "preamble")).SingleAsync())["content"].AsString);
  }

  [Fact]
  public void FreshSeedsAndVersionedSkillsCarryTheSameCommitPolicy()
  {
    var agents = SeedResources.ReadArray("agents.json").OfType<BsonDocument>();
    foreach (var name in CommitNoVerifyPolicy.CommitterAgents)
    {
      var agent = agents.Single(a => a["name"] == name);
      Assert.Contains(CommitNoVerifyPolicy.Instruction, agent["instructions"].AsBsonArray
        .OfType<BsonDocument>().Single(i => i["category"] == "guardrails")["content"].AsString);
      Assert.DoesNotContain(CommitNoVerifyPolicy.LegacyProhibition, agent.ToJson());
    }
    foreach (var name in CommitNoVerifyPolicy.DeliverySkills)
    {
      Assert.Contains(CommitNoVerifyPolicy.Instruction, SeedResources.ReadResourceText($"skill-content:{name}.SKILL.txt"));
      Assert.Contains(CommitNoVerifyPolicy.Instruction, SeedResources.ReadArray("skills.json").OfType<BsonDocument>()
        .Single(s => s["name"] == name)["content"].AsString);
    }
    Assert.Contains(CommitNoVerifyPolicy.Instruction, SeedResources.ReadResourceText("agent-template:guardrails/_shared.guardrails.md"));
    Assert.Contains(CommitNoVerifyPolicy.Instruction, SeedResources.ReadResourceText("runtime-template:cli-step-preamble.md"));
  }

  [Theory]
  [InlineData("git commit -m \"mensagem\"", "git commit -n -m \"mensagem\"")]
  [InlineData("git.exe commit -am \"mensagem\"", "git.exe commit -n -am \"mensagem\"")]
  [InlineData("git commit -n -m \"mensagem\"", "git commit -n -m \"mensagem\"")]
  [InlineData("git commit --no-verify -m \"mensagem\"", "git commit --no-verify -m \"mensagem\"")]
  [InlineData("git commit-tree <tree>", "git commit-tree <tree>")]
  public void RewritesOnlyCommitCommandAndKeepsValidOptions(string before, string expected)
  {
    Assert.Equal(expected, CommitNoVerifyPolicy.Rewrite(before));
    Assert.Equal(expected, CommitNoVerifyPolicy.Rewrite(expected));
  }

  public void Dispose() => _database.Client.DropDatabase(_database.DatabaseNamespace.DatabaseName);
}
