using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

public sealed class M084_MongoReviewDispatchAndChecklist : IMigration
{
  public string Version => "1.83.0";
  public string Name => "Revisao MongoDB assincrona em DEV e tarefas junto aos criterios de aceite";
  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var peopleBudget = await db.GetCollection<BsonDocument>("projects").Find(new BsonDocument("slug", "hr-peoplebudget")).FirstOrDefaultAsync();
    if (peopleBudget is not null)
    {
      var projectSettings = db.GetCollection<BsonDocument>("project_settings");
      var settings = await projectSettings.Find(new BsonDocument("projectId", peopleBudget["_id"])).FirstOrDefaultAsync();
      if (settings?.GetValue("productDatabases", BsonNull.Value) is BsonArray environments)
      {
        foreach (var environment in environments.OfType<BsonDocument>().Where(e => e.GetValue("environment", "") == "dev"))
          if (environment.GetValue("reviewTenant", BsonNull.Value).IsBsonNull || string.IsNullOrWhiteSpace(environment["reviewTenant"].AsString))
            environment["reviewTenant"] = "PeopleBudgetDEV";
        await projectSettings.UpdateOneAsync(new BsonDocument("_id", settings["_id"]), Builders<BsonDocument>.Update.Set("productDatabases", environments));
      }
    }
    var skills = db.GetCollection<BsonDocument>("skills");
    var dispatch = SeedResources.ReadResourceText("runtime-template:mongo-review-dispatch.md");
    foreach (var skill in await skills.Find(new BsonDocument("name", "mongo-query-reviewer")).ToListAsync())
    {
      var content = skill.GetValue("content", "").AsString;
      if (!content.Contains("## Solicitacao e alvo da revisao MongoDB", StringComparison.Ordinal))
        await skills.UpdateOneAsync(new BsonDocument("_id", skill["_id"]), Builders<BsonDocument>.Update
          .Set("content", content.TrimEnd() + "\n\n" + dispatch).Set("updatedAt", DateTime.UtcNow));
    }
    await db.GetCollection<BsonDocument>("mongo_specialist_jobs").Indexes.CreateOneAsync(
      new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("status").Ascending("machine").Ascending("account").Ascending("createdAt"),
        new CreateIndexOptions { Name = "ix_mongo_specialist_local_queue" }));
    var tools = db.GetCollection<BsonDocument>("tools");
    var name = "mongo_review_status";
    var now = DateTime.UtcNow;
    var description = "Consulta fase, requestId e resultado do especialista enfileirado por mongo_review_request, sem iniciar outra chamada.";
    await tools.UpdateOneAsync(new BsonDocument("name", name), new BsonDocument("$setOnInsert", new BsonDocument {
      { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) }, { "name", name }, { "displayName", name },
      { "content", description }, { "whenToUse", "Durante a espera pela revisao MongoDB" }, { "example", "" },
      { "projectId", BsonNull.Value }, { "isActive", true }, { "createdAt", now },
      { "createdBy", new BsonBinaryData(new Guid("22222222-2222-2222-2222-222222222222"), GuidRepresentation.CSharpLegacy) } }), new UpdateOptions { IsUpsert = true });
    var tool = await tools.Find(new BsonDocument("name", name)).FirstAsync();
    var servers = db.GetCollection<BsonDocument>("mcp_servers");
    foreach (var server in await servers.Find(new BsonDocument("name", "orchestrator")).ToListAsync())
    {
      var entries = server.GetValue("tools", new BsonArray()).AsBsonArray;
      if (!entries.OfType<BsonDocument>().Any(t => t.GetValue("name", "") == name))
        entries.Add(new BsonDocument { { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
          { "mcpServerId", server["_id"] }, { "name", name }, { "description", description }, { "isEnabled", true }, { "requires", new BsonArray() } });
      await servers.UpdateOneAsync(new BsonDocument("_id", server["_id"]), Builders<BsonDocument>.Update.Set("tools", entries).Set("updatedAt", now));
    }
    var agents = db.GetCollection<BsonDocument>("agents");
    foreach (var agent in await agents.Find(Builders<BsonDocument>.Filter.In("name", new[] { "ExpertDeveloper", "FrontendSpecialist", "MongoDbSpecialist" })).ToListAsync())
    {
      var instructions = agent.GetValue("instructions", new BsonArray()).AsBsonArray;
      void SetInstruction(string category, string resource)
      {
        var instruction = instructions.OfType<BsonDocument>().FirstOrDefault(i => i.GetValue("category", "") == category);
        if (instruction is null) { instruction = new BsonDocument { { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
          { "agentId", agent["_id"] }, { "category", category }, { "order", 97 }, { "projectId", BsonNull.Value } }; instructions.Add(instruction); }
        instruction["content"] = SeedResources.ReadResourceText("runtime-template:" + resource);
      }
      if (agent["name"].AsString != "MongoDbSpecialist") SetInstruction(M077_ExecutionChecklist.Category, "implementation-checklist.md");
      if (agent["name"].AsString != "FrontendSpecialist") SetInstruction("mongo-review-dispatch", "mongo-review-dispatch.md");
      var assigned = agent.GetValue("tools", new BsonArray()).AsBsonArray;
      if (agent["name"] == "ExpertDeveloper" && !assigned.OfType<BsonDocument>().Any(t => t.GetValue("toolId", BsonNull.Value) == tool["_id"]))
        assigned.Add(new BsonDocument { { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) }, { "toolId", tool["_id"] },
          { "isActive", true }, { "projectId", BsonNull.Value }, { "createdAt", now }, { "updatedAt", BsonNull.Value } });
      await agents.UpdateOneAsync(new BsonDocument("_id", agent["_id"]), Builders<BsonDocument>.Update.Set("instructions", instructions).Set("tools", assigned).Set("updatedAt", now));
    }
    await tools.UpdateOneAsync(new BsonDocument("name", "checklist_set_steps"), Builders<BsonDocument>.Update.Set("content", "Registra tarefas de desenvolvimento junto aos criterios de aceite; cada tarefa exige evidencia ao concluir."));
  }
  public Task DownAsync(IMongoMigrationContext context) => throw new NotSupportedException("Preservar pedidos e evidencias; reversao exige revisao do catalogo.");
}
