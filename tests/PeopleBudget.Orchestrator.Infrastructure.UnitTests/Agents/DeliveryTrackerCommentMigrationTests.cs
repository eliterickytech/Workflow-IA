using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Agents;

[Collection("mongo")]
public class DeliveryTrackerCommentMigrationTests(MongoFixture fixture) : IDisposable
{
  private static readonly string[] Implementers = ["ExpertDeveloper", "FrontendSpecialist"];
  private readonly IMongoDatabase _database = fixture.Database.Client.GetDatabase("delivery_tracker_" + Guid.NewGuid().ToString("N"));
  private IMongoCollection<BsonDocument> Agents => _database.GetCollection<BsonDocument>("agents");
  private IMongoCollection<BsonDocument> Skills => _database.GetCollection<BsonDocument>("skills");
  private IMongoCollection<BsonDocument> Templates => _database.GetCollection<BsonDocument>("prompt_templates");
  private MongoMigrationContext Context => new(_database, new ConfigurationBuilder().Build());
  public void Dispose() => _database.Client.DropDatabase(_database.DatabaseNamespace.DatabaseName);

  private static BsonDocument Instruction(BsonValue agentId, string category, string content, int order) => new()
  {
    { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
    { "agentId", agentId }, { "category", category }, { "content", content },
    { "order", order }, { "projectId", BsonNull.Value }, { "provenance", BsonNull.Value },
  };

  private async Task<List<BsonDocument>> SeedAsync()
  {
    var agents = SeedResources.ReadArray("agents.json").OfType<BsonDocument>().Select(a => a.DeepClone().AsBsonDocument).ToList();
    var backend = agents.Single(a => a["name"] == "ExpertDeveloper");
    backend["instructions"].AsBsonArray.Add(Instruction(backend["_id"], "subagente-devops", "Branch e PR pelo Devops.", 95));
    var projectCopy = backend.DeepClone().AsBsonDocument;
    projectCopy["_id"] = new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);
    projectCopy["projectId"] = new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);
    agents.Add(projectCopy);
    var devops = agents.Single(a => a["name"] == "DevopsEngineer");
    devops["instructions"].AsBsonArray.Add(Instruction(devops["_id"], "papel-subagente", "Voce tambem atua como SUBAGENTE.", 95));
    await Agents.InsertManyAsync(agents);
    await new M068_ImplementersJiraCycle().UpAsync(Context);
    await Skills.InsertOneAsync(new BsonDocument { { "_id", Guid.NewGuid().ToString() }, { "name", "git-pr-open" }, { "content", "antigo" } });
    return agents;
  }

  private async Task<List<BsonDocument>> Snapshot()
    => await Agents.Find(Builders<BsonDocument>.Filter.Empty).Sort(Builders<BsonDocument>.Sort.Ascending("_id")).ToListAsync();

  [Fact]
  public async Task AppendsPostPrStepDevopsReturnSkillAndTemplatesOnce()
  {
    var seed = await SeedAsync();
    var others = seed.Where(a => !Implementers.Contains(a["name"].AsString) && a["name"] != "DevopsEngineer").Select(a => a["_id"]).ToHashSet();

    await new M073_DeliveryTrackerCommentAndClosure().UpAsync(Context);
    var first = await Snapshot();
    var firstSkill = await Skills.Find(Builders<BsonDocument>.Filter.Empty).SingleAsync();
    await new M073_DeliveryTrackerCommentAndClosure().UpAsync(Context);
    var second = await Snapshot();

    Assert.Equal(first.Select(a => a.GetValue("instructions", BsonNull.Value)), second.Select(a => a.GetValue("instructions", BsonNull.Value)));
    Assert.Equal(first.Select(a => a.GetValue("sectionData", BsonNull.Value)), second.Select(a => a.GetValue("sectionData", BsonNull.Value)));
    Assert.Equal(firstSkill["content"], (await Skills.Find(Builders<BsonDocument>.Filter.Empty).SingleAsync())["content"]);
    Assert.Equal(M073_DeliveryTrackerCommentAndClosure.TemplateKeys.Length, (int)await Templates.CountDocumentsAsync(Builders<BsonDocument>.Filter.Empty));

    var implementers = second.Where(a => Implementers.Contains(a["name"].AsString)).ToList();
    Assert.Equal(3, implementers.Count);
    foreach (var agent in implementers)
    {
      var cycle = Assert.Single(agent["instructions"].AsBsonArray.OfType<BsonDocument>(), i => i["category"] == M068_ImplementersJiraCycle.Category)["content"].AsString;
      Assert.StartsWith(M068_ImplementersJiraCycle.Instruction.TrimEnd(), cycle);
      Assert.Equal(2, cycle.Split("7. OBRIGATORIO depois do PR").Length);
      Assert.Contains("jira_create_comment", cycle[M068_ImplementersJiraCycle.Instruction.TrimEnd().Length..]);
      Assert.Contains("track_activity end-activity", cycle);
      var criterios = agent["sectionData"]["criterios"].AsString;
      Assert.Equal(2, criterios.Split(M073_DeliveryTrackerCommentAndClosure.CriteriaLine).Length);
    }

    var devops = Assert.Single(second, a => a["name"] == "DevopsEngineer");
    var role = Assert.Single(devops["instructions"].AsBsonArray.OfType<BsonDocument>(), i => i["category"] == "papel-subagente")["content"].AsString;
    Assert.StartsWith("Voce tambem atua como SUBAGENTE.", role);
    Assert.Contains("PRS:", role);

    Assert.Contains("Etapa 7 - Comentario no tracker e fechamento", firstSkill["content"].AsString);

    foreach (var other in seed.Where(a => others.Contains(a["_id"])))
      Assert.Equal(other, second.Single(a => a["_id"] == other["_id"]));
  }

  [Fact]
  public async Task KeepsCycleEditedInThePortalAndCreatesMissingCycle()
  {
    var frontend = SeedResources.ReadArray("agents.json").OfType<BsonDocument>().Single(a => a["name"] == "FrontendSpecialist").DeepClone().AsBsonDocument;
    frontend["instructions"].AsBsonArray.Add(Instruction(frontend["_id"], M068_ImplementersJiraCycle.Category, "Ciclo editado no Portal.", 120));
    var backend = SeedResources.ReadArray("agents.json").OfType<BsonDocument>().Single(a => a["name"] == "ExpertDeveloper").DeepClone().AsBsonDocument;
    await Agents.InsertManyAsync([frontend, backend]);

    await new M073_DeliveryTrackerCommentAndClosure().UpAsync(Context);

    var savedFront = await Agents.Find(Builders<BsonDocument>.Filter.Eq("_id", frontend["_id"])).SingleAsync();
    var front = Assert.Single(savedFront["instructions"].AsBsonArray.OfType<BsonDocument>(), i => i["category"] == M068_ImplementersJiraCycle.Category);
    Assert.StartsWith("Ciclo editado no Portal.\n7. OBRIGATORIO depois do PR", front["content"].AsString);
    Assert.Equal(120, front["order"].ToInt32());

    var savedBack = await Agents.Find(Builders<BsonDocument>.Filter.Eq("_id", backend["_id"])).SingleAsync();
    var back = Assert.Single(savedBack["instructions"].AsBsonArray.OfType<BsonDocument>(), i => i["category"] == M068_ImplementersJiraCycle.Category);
    Assert.StartsWith(M068_ImplementersJiraCycle.Instruction.TrimEnd(), back["content"].AsString);
    Assert.Contains("7. OBRIGATORIO depois do PR", back["content"].AsString);
  }
}
