using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

public sealed class M085_StageChecklists : IMigration
{
  public string Version => "1.84.0";
  public string Name => "Checklists obrigatorios do desenvolvedor, revisor e PO por etapa e tentativa";
  public async Task UpAsync(IMongoMigrationContext context)
  {
    var agents = context.Database.GetCollection<BsonDocument>("agents");
    var tools = await context.Database.GetCollection<BsonDocument>("tools")
      .Find(Builders<BsonDocument>.Filter.In("name", new[] { "checklist_get", "checklist_check", "checklist_set_steps" })).ToListAsync();
    foreach (var agent in await agents.Find(Builders<BsonDocument>.Filter.In("name",
      new[] { "ExpertDeveloper", "CodeReviewer", "ProductOwnerFinal" })).ToListAsync())
    {
      var instructions = agent.GetValue("instructions", new BsonArray()).AsBsonArray;
      var instruction = instructions.OfType<BsonDocument>().FirstOrDefault(i => i.GetValue("category", "") == M077_ExecutionChecklist.Category);
      if (instruction is null)
      {
        instruction = new BsonDocument { { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
          { "agentId", agent["_id"] }, { "category", M077_ExecutionChecklist.Category }, { "order", 97 }, { "projectId", BsonNull.Value } };
        instructions.Add(instruction);
      }
      instruction["content"] = SeedResources.ReadResourceText("runtime-template:stage-checklist.md");
      var assigned = agent.GetValue("tools", new BsonArray()).AsBsonArray;
      foreach (var tool in tools.Where(t => t["name"] != "checklist_set_steps" || agent["name"] == "ExpertDeveloper"))
      {
        var assignment = assigned.OfType<BsonDocument>().FirstOrDefault(t => t.GetValue("toolId", BsonNull.Value) == tool["_id"]);
        if (assignment is not null) assignment["isActive"] = true;
        else
          assigned.Add(new BsonDocument { { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
            { "toolId", tool["_id"] }, { "isActive", true }, { "projectId", BsonNull.Value }, { "createdAt", DateTime.UtcNow }, { "updatedAt", BsonNull.Value } });
      }
      await agents.UpdateOneAsync(new BsonDocument("_id", agent["_id"]), Builders<BsonDocument>.Update
        .Set("instructions", instructions).Set("tools", assigned).Set("updatedAt", DateTime.UtcNow));
    }
    await context.Database.GetCollection<BsonDocument>("tools").UpdateOneAsync(new BsonDocument("name", "checklist_check"),
      Builders<BsonDocument>.Update.Set("content", "Marca item da etapa com stepOrder, stepRunId e evidencia; criterios e tarefas mantem os ids ac-N e step-N. Finalizacao exclusiva do sistema."));
  }
  public Task DownAsync(IMongoMigrationContext context) => throw new NotSupportedException("Preservar evidencias por etapa e tentativa.");
}
