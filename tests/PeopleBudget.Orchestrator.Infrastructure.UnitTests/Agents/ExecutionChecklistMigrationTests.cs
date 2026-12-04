using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Agents;

/// <summary>
/// M077: tools do checklist no catalogo do servidor orchestrator e nos implementadores (inclusive copia
/// por projeto), instrucao logo apos a ciclo-jira, linha nos criterios e templates do gate, uma vez so.
/// </summary>
[Collection("mongo")]
public class ExecutionChecklistMigrationTests(MongoFixture fixture) : IDisposable
{
  private static readonly string[] Implementers = ["ExpertDeveloper", "FrontendSpecialist"];
  private readonly IMongoDatabase _database = fixture.Database.Client.GetDatabase("execution_checklist_" + Guid.NewGuid().ToString("N"));
  private IMongoCollection<BsonDocument> Agents => _database.GetCollection<BsonDocument>("agents");
  private IMongoCollection<BsonDocument> Servers => _database.GetCollection<BsonDocument>("mcp_servers");
  private IMongoCollection<BsonDocument> Tools => _database.GetCollection<BsonDocument>("tools");
  private IMongoCollection<BsonDocument> Templates => _database.GetCollection<BsonDocument>("prompt_templates");
  private MongoMigrationContext Context => new(_database, new ConfigurationBuilder().Build());
  public void Dispose() => _database.Client.DropDatabase(_database.DatabaseNamespace.DatabaseName);

  private async Task SeedAsync()
  {
    var agents = SeedResources.ReadArray("agents.json").OfType<BsonDocument>().Select(a => a.DeepClone().AsBsonDocument).ToList();
    var backend = agents.Single(a => a["name"] == "ExpertDeveloper");
    var projectCopy = backend.DeepClone().AsBsonDocument;
    projectCopy["_id"] = new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);
    projectCopy["projectId"] = new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);
    agents.Add(projectCopy);
    await Agents.InsertManyAsync(agents);
    await new M068_ImplementersJiraCycle().UpAsync(Context);
    await Servers.InsertOneAsync(new BsonDocument
    {
      { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) }, { "name", "orchestrator" }, { "tools", new BsonArray() },
    });
  }

  private async Task<List<BsonDocument>> Snapshot()
    => await Agents.Find(Builders<BsonDocument>.Filter.Empty).Sort(Builders<BsonDocument>.Sort.Ascending("_id")).ToListAsync();

  [Fact]
  public async Task ToolsInstrucaoCriterioETemplatesUmaVez()
  {
    await SeedAsync();

    await new M077_ExecutionChecklist().UpAsync(Context);
    var first = await Snapshot();
    await new M077_ExecutionChecklist().UpAsync(Context);
    var second = await Snapshot();

    Assert.Equal(first.Select(a => a.ToJson()), second.Select(a => a.ToJson()));
    Assert.Equal(3, await Tools.CountDocumentsAsync(Builders<BsonDocument>.Filter.Empty));
    Assert.Equal(M077_ExecutionChecklist.TemplateKeys.Length, (int)await Templates.CountDocumentsAsync(Builders<BsonDocument>.Filter.Empty));
    var server = await Servers.Find(Builders<BsonDocument>.Filter.Empty).SingleAsync();
    Assert.Equal(["checklist_get", "checklist_set_steps", "checklist_check"],
      server["tools"].AsBsonArray.Select(t => t["name"].AsString));

    var toolIds = (await Tools.Find(Builders<BsonDocument>.Filter.Empty).ToListAsync()).Select(t => t["_id"]).ToHashSet();
    var implementers = second.Where(a => Implementers.Contains(a["name"].AsString)).ToList();
    Assert.Equal(3, implementers.Count);
    foreach (var agent in implementers)
    {
      var instructions = agent["instructions"].AsBsonArray.OfType<BsonDocument>().ToList();
      var index = instructions.FindIndex(i => i["category"] == M077_ExecutionChecklist.Category);
      Assert.Equal(M068_ImplementersJiraCycle.Category, instructions[index - 1]["category"].AsString);
      Assert.Contains("checklist_set_steps", instructions[index]["content"].AsString);
      Assert.Equal(3, agent["tools"].AsBsonArray.Count(t => toolIds.Contains(t["toolId"])));
      if (agent.GetValue("sectionData", BsonNull.Value) is BsonDocument { } sections && sections.Contains("criterios"))
        Assert.Equal(2, sections["criterios"].AsString.Split(M077_ExecutionChecklist.CriteriaLine).Length);
    }

    var others = second.Where(a => !Implementers.Contains(a["name"].AsString));
    Assert.All(others, a => Assert.DoesNotContain(a.GetValue("instructions", new BsonArray()).AsBsonArray.OfType<BsonDocument>(),
      i => i.GetValue("category", BsonNull.Value) == M077_ExecutionChecklist.Category));
  }
}
