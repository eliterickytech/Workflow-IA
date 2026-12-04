using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Agents;

[Collection("mongo")]
public class ImplementersJiraCycleMigrationTests(MongoFixture fixture) : IDisposable
{
  private static readonly string[] Implementers = ["ExpertDeveloper", "FrontendSpecialist"];
  private readonly IMongoDatabase _database = fixture.Database.Client.GetDatabase("jira_cycle_" + Guid.NewGuid().ToString("N"));
  private IMongoCollection<BsonDocument> Agents => _database.GetCollection<BsonDocument>("agents");
  private Task Run() => new M068_ImplementersJiraCycle().UpAsync(new MongoMigrationContext(_database, new ConfigurationBuilder().Build()));
  public void Dispose() => _database.Client.DropDatabase(_database.DatabaseNamespace.DatabaseName);

  /// <summary>Agentes do seed como estavam antes da correcao do passo 8.</summary>
  private static List<BsonDocument> SeedAgents()
  {
    var agents = SeedResources.ReadArray("agents.json").OfType<BsonDocument>().Select(a => a.DeepClone().AsBsonDocument).ToList();
    foreach (var agent in agents.Where(a => Implementers.Contains(a["name"].AsString)))
    {
      var sections = agent["sectionData"].AsBsonDocument;
      sections["tarefa"] = System.Text.RegularExpressions.Regex.Replace(
        sections["tarefa"].AsString, @"(?m)^8\.[^\r\n]*", _ => M068_ImplementersJiraCycle.LegacyDeliveryStep);
    }
    return agents;
  }

  private static BsonDocument DevopsInstruction(BsonValue agentId) => new()
  {
    { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
    { "agentId", agentId }, { "category", "subagente-devops" }, { "content", "Branch e PR pelo Devops." },
    { "order", 95 }, { "projectId", BsonNull.Value }, { "provenance", BsonNull.Value },
  };

  [Fact]
  public async Task AddsJiraCycleOnceFixesDeliveryStepAndLeavesOtherAgentsUntouched()
  {
    var seed = SeedAgents();
    var backend = seed.Single(a => a["name"] == "ExpertDeveloper");
    backend["instructions"].AsBsonArray.Add(DevopsInstruction(backend["_id"]));
    var projectCopy = backend.DeepClone().AsBsonDocument;
    projectCopy["_id"] = new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);
    projectCopy["projectId"] = new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);
    seed.Add(projectCopy);
    await Agents.InsertManyAsync(seed);
    var others = seed.Where(a => !Implementers.Contains(a["name"].AsString)).ToList();
    Assert.NotEmpty(others);

    await Run();
    var first = await Agents.Find(Builders<BsonDocument>.Filter.In("name", Implementers)).Sort(Builders<BsonDocument>.Sort.Ascending("_id")).ToListAsync();
    await Run();
    var second = await Agents.Find(Builders<BsonDocument>.Filter.In("name", Implementers)).Sort(Builders<BsonDocument>.Sort.Ascending("_id")).ToListAsync();

    Assert.Equal(3, second.Count);
    Assert.Equal(first.Select(a => a["instructions"]), second.Select(a => a["instructions"]));
    Assert.Equal(first.Select(a => a["sectionData"]), second.Select(a => a["sectionData"]));
    foreach (var agent in second)
    {
      var instructions = agent["instructions"].AsBsonArray.OfType<BsonDocument>().ToList();
      var cycle = Assert.Single(instructions, i => i["category"] == M068_ImplementersJiraCycle.Category);
      Assert.Equal(M068_ImplementersJiraCycle.Instruction, cycle["content"].AsString);
      Assert.Equal(agent["_id"], cycle["agentId"]);
      Assert.Contains("jira_create_worklog", cycle["content"].AsString);
      var devops = instructions.FirstOrDefault(i => i["category"] == "subagente-devops");
      if (devops is not null)
      {
        Assert.Equal(96, cycle["order"].ToInt32());
        Assert.Equal(instructions.IndexOf(devops) + 1, instructions.IndexOf(cycle));
      }

      var tarefa = agent["sectionData"]["tarefa"].AsString;
      Assert.Contains(M068_ImplementersJiraCycle.DeliveryStep, tarefa);
      Assert.DoesNotContain("usando as skills de PR injetadas", tarefa);
      Assert.StartsWith("0. Antes de editar codigo", tarefa);
      Assert.Contains("1. Carregue os padroes de stack", tarefa);
    }

    foreach (var other in others)
      Assert.Equal(other, await Agents.Find(Builders<BsonDocument>.Filter.Eq("_id", other["_id"])).SingleAsync());
  }

  [Fact]
  public async Task KeepsDeliveryStepEditedInThePortalAndRewritesExistingInstruction()
  {
    var frontend = SeedAgents().Single(a => a["name"] == "FrontendSpecialist");
    frontend["sectionData"]["tarefa"] = "1. Passo editado no Portal.";
    frontend["instructions"].AsBsonArray.Add(new BsonDocument
    {
      { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
      { "agentId", frontend["_id"] }, { "category", M068_ImplementersJiraCycle.Category }, { "content", "Texto antigo." },
      { "order", 120 }, { "projectId", BsonNull.Value }, { "provenance", BsonNull.Value },
    });
    await Agents.InsertOneAsync(frontend);

    await Run();
    var saved = await Agents.Find(Builders<BsonDocument>.Filter.Eq("_id", frontend["_id"])).SingleAsync();

    Assert.Equal("1. Passo editado no Portal.", saved["sectionData"]["tarefa"].AsString);
    var cycle = Assert.Single(saved["instructions"].AsBsonArray.OfType<BsonDocument>(), i => i["category"] == M068_ImplementersJiraCycle.Category);
    Assert.Equal(M068_ImplementersJiraCycle.Instruction, cycle["content"].AsString);
    Assert.Equal(120, cycle["order"].ToInt32());
  }
}
