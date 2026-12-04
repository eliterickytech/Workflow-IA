using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>Especialista, conteudo, tools de evidencia e revisao obrigatoria do Backend.</summary>
public sealed class M055_MongoDbSpecialistAndEfficiency : IMigration
{
  public string Version => "1.54.0";
  public string Name => "MongoDbSpecialist obrigatorio antes do commit e evidencias de eficiencia";
  private static readonly Guid SystemUser = new("22222222-2222-2222-2222-222222222222");
  private static readonly string[] ReviewTools =
    ["mongo_review_begin", "mongo_review_submit", "mongo_review_capture", "mongo_review_check", "mongo_review_detail"];
  private static readonly string[] ProductTools =
    ["product_db_list_tenants", "product_db_list_collections", "product_db_find", "product_db_count", "product_db_aggregate",
      "product_db_explain", "product_db_explain_query", "product_db_indexes", "product_db_stats"];
  private const string BackendInstruction = """
    Revisao MongoDB e obrigatoria em TODA atividade Backend antes de qualquer commit.
    1. Ao iniciar, registre a entrega por mongo_review_require, com executionId e repositorios.
    2. Quando houver alteracao MongoDB, preserve baseline antes da mudanca e evidencias do cenario.
    3. Depois de implementar e validar build/testes, prepare no index Git somente os arquivos documentados da entrega.
    4. Chame subagente_mongo (MongoDbSpecialist), ou mongo_review_request quando estiver pelo gateway de uma CLI.
       Passe executionId, repositorios, escopo, arquivos staged, testes e evidencias. Ele abre e registra o parecer.
       Mesmo sem impacto MongoDB, a chamada e obrigatoria e registra no-impact, sem ganho artificial de zero.
    5. Corrija problemas bloqueantes e solicite nova revisao quando o index mudar. O Devops deve executar
       mongo_review_check antes do commit e nao pode substituir o parecer por uma declaracao no prompt.
    Ganhos so sao medidos pelas tools; recomendacao sem aplicacao ou sem comparativo permanece nao medida.
    """;

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var now = DateTime.UtcNow;
    var agents = db.GetCollection<BsonDocument>("agents");
    var skills = db.GetCollection<BsonDocument>("skills");
    var tools = db.GetCollection<BsonDocument>("tools");
    var servers = db.GetCollection<BsonDocument>("mcp_servers");
    var backend = await agents.Find(new BsonDocument("name", "ExpertDeveloper")).FirstOrDefaultAsync()
      ?? throw new InvalidOperationException("Backend deve estar cadastrado antes do especialista.");
    var source = await agents.Find(new BsonDocument("name", "CodeReviewer")).FirstOrDefaultAsync() ?? backend;

    var allNames = ReviewTools.Concat(ProductTools).Concat(["mongo_review_request", "mongo_review_require"]).ToArray();
    foreach (var name in allNames)
    {
      var content = name.StartsWith("mongo_review_", StringComparison.Ordinal)
        ? $"Evidencias MongoDB: {name}. Dados medidos pelo servidor, revisao e escopo por execucao."
        : $"Leitura MongoDB do produto: {name}. Ambiente e tenant explicitos, somente leitura.";
      await tools.UpdateOneAsync(new BsonDocument("name", name), Builders<BsonDocument>.Update
        .SetOnInsert("_id", Id()).SetOnInsert("name", name).SetOnInsert("displayName", name)
        .SetOnInsert("content", content).SetOnInsert("whenToUse", string.Empty).SetOnInsert("example", string.Empty)
        .SetOnInsert("createdBy", new BsonBinaryData(SystemUser, GuidRepresentation.CSharpLegacy))
        .SetOnInsert("projectId", BsonNull.Value).SetOnInsert("createdAt", now).SetOnInsert("isActive", true),
        new UpdateOptions { IsUpsert = true });
    }

    foreach (var server in await servers.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync())
    {
      var serverName = server.GetValue("name", string.Empty).AsString;
      var names = serverName == "orchestrator" ? ReviewTools.Concat(["mongo_review_request", "mongo_review_require"]).ToArray()
        : serverName.StartsWith("mongodb-", StringComparison.Ordinal) ? ["product_db_explain_query"] : [];
      if (names.Length == 0) continue;
      var entries = server.GetValue("tools", new BsonArray()).AsBsonArray;
      foreach (var name in names)
      {
        if (entries.OfType<BsonDocument>().Any(t => t.GetValue("name", string.Empty) == name)) continue;
        entries.Add(new BsonDocument { { "_id", Id() }, { "mcpServerId", server["_id"] },
          { "name", name }, { "description", $"Revisao e evidencia MongoDB: {name}" },
          { "isEnabled", true }, { "requires", new BsonArray() } });
      }
      await servers.UpdateOneAsync(new BsonDocument("_id", server["_id"]),
        Builders<BsonDocument>.Update.Set("tools", entries).Set("updatedAt", now));
    }

    const string skillName = "mongo-query-reviewer";
    var skillContent = SeedResources.ReadResourceText($"skill-content:{skillName}.SKILL.txt");
    var skill = await skills.Find(new BsonDocument("name", skillName)).FirstOrDefaultAsync();
    var skillId = skill?.GetValue("_id") ?? Id();
    var skillUpdate = Builders<BsonDocument>.Update.Set("content", skillContent)
      .Set("description", "Revisao MongoDB obrigatoria do Backend, com evidencias e ganhos medidos pelo gateway.")
      .Set("displayName", "Revisao MongoDB").Set("requires", new BsonArray()).Set("isActive", true)
      .Set("updatedAt", now).SetOnInsert("_id", skillId).SetOnInsert("name", skillName)
      .SetOnInsert("category", "Database").SetOnInsert("mCPServerName", BsonNull.Value)
      .SetOnInsert("mCPToolName", BsonNull.Value).SetOnInsert("autoInvoke", false).SetOnInsert("isReadOnly", true)
      .SetOnInsert("projectId", BsonNull.Value).SetOnInsert("parameters", new BsonArray())
      .SetOnInsert("createdAt", now).SetOnInsert("createdBy", new BsonBinaryData(SystemUser, GuidRepresentation.CSharpLegacy));
    await skills.UpdateOneAsync(new BsonDocument("name", skillName), skillUpdate, new UpdateOptions { IsUpsert = true });
    await SkillSeedAttachments.AttachMissingAsync(skills);

    var toolDocs = await tools.Find(Builders<BsonDocument>.Filter.In("name", allNames)).ToListAsync();
    var existing = await agents.Find(new BsonDocument("name", "MongoDbSpecialist")).FirstOrDefaultAsync();
    var specialist = existing ?? source.DeepClone().AsBsonDocument;
    specialist["_id"] = existing?.GetValue("_id") ?? Id();
    specialist["name"] = "MongoDbSpecialist";
    specialist["displayName"] = "Mongo";
    specialist["description"] = "Especialista MongoDB: revisao de consultas, indices e evidencias de eficiencia antes do commit Backend.";
    specialist["projectId"] = BsonNull.Value;
    specialist["isActive"] = true;
    specialist["promptFormId"] = BsonNull.Value;
    specialist["promptFormIdWhenRefined"] = BsonNull.Value;
    specialist["subProjectScope"] = BsonNull.Value;
    if (existing is null) specialist["createdAt"] = now;
    specialist["sectionData"] = new BsonDocument();
    specialist["fields"] = new BsonArray();
    specialist["outputs"] = new BsonArray();
    specialist["subAgentIds"] = new BsonArray();
    specialist["skills"] = new BsonArray { Assignment("skillId", skillId, now) };
    var databaseSkill = await skills.Find(new BsonDocument("name", "product-database-query")).FirstOrDefaultAsync();
    if (databaseSkill is not null) specialist["skills"].AsBsonArray.Add(Assignment("skillId", databaseSkill["_id"], now));
    specialist["tools"] = new BsonArray(toolDocs.Where(t => ReviewTools.Concat(ProductTools).Contains(t["name"].AsString))
      .Select(t => Assignment("toolId", t["_id"], now)));
    specialist["instructions"] = new BsonArray
    {
      Instruction("persona", "Voce e MongoDbSpecialist. Siga a skill mongo-query-reviewer e registre parecer por repositorio no banco. Nao altere codigo nem dados do produto. Nunca invente ganho ou declare revisao concluida sem registrar pelas tools.", now)
    };
    specialist["updatedAt"] = now;
    await agents.ReplaceOneAsync(new BsonDocument("name", "MongoDbSpecialist"), specialist, new ReplaceOptions { IsUpsert = true });

    foreach (var agent in await agents.Find(new BsonDocument("name", "ExpertDeveloper")).ToListAsync())
    {
      var instructions = agent.GetValue("instructions", new BsonArray()).AsBsonArray;
      var previous = instructions.OfType<BsonDocument>().FirstOrDefault(i => i.GetValue("category", string.Empty) == "mongo-review-required");
      if (previous is null) instructions.Add(Instruction("mongo-review-required", BackendInstruction, now));
      else previous["content"] = BackendInstruction;
      await agents.UpdateOneAsync(new BsonDocument("_id", agent["_id"]), Builders<BsonDocument>.Update
        .AddToSet("subAgentIds", specialist["_id"]).Set("instructions", instructions).Set("updatedAt", now));
      await AssignTools(agents, agent, toolDocs.Where(t => t["name"].AsString is "mongo_review_request" or "mongo_review_require" or "mongo_review_check"), now);
    }
    foreach (var agent in await agents.Find(new BsonDocument("name", "DevopsEngineer")).ToListAsync())
      await AssignTools(agents, agent, toolDocs.Where(t => t["name"] == "mongo_review_check"), now);
    await skills.UpdateManyAsync(new BsonDocument("name", "git-pr-open"), Builders<BsonDocument>.Update
      .Set("content", SeedResources.ReadResourceText("skill-content:git-pr-open.SKILL.txt")).Set("updatedAt", now));
    await skills.UpdateManyAsync(new BsonDocument("name", "product-database-query"), Builders<BsonDocument>.Update
      .Set("content", SeedResources.ReadResourceText("skill-content:product-database-query.SKILL.txt")).Set("updatedAt", now));

    await db.GetCollection<BsonDocument>("mongo_reviews").Indexes.CreateManyAsync([
      new CreateIndexModel<BsonDocument>(new BsonDocument { { "executionId", 1 }, { "repository", 1 }, { "createdAt", -1 } }),
      new CreateIndexModel<BsonDocument>(new BsonDocument { { "projectId", 1 }, { "activityId", 1 }, { "createdAt", -1 } })]);
    await db.GetCollection<BsonDocument>("mongo_read_captures").Indexes.CreateOneAsync(
      new CreateIndexModel<BsonDocument>(new BsonDocument { { "reviewId", 1 }, { "capturedAt", 1 } }));
    Console.WriteLine("  [OK] Especialista MongoDB, conteudo, tools e indices de evidencia registrados. Sincronizacao permanece manual.");
  }

  private static BsonBinaryData Id() => new(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);
  private static BsonDocument Assignment(string key, BsonValue id, DateTime now) => new()
  {
    { "_id", Id() }, { key, id }, { "isActive", true }, { "projectId", BsonNull.Value }, { "createdAt", now }, { "updatedAt", BsonNull.Value }
  };
  private static BsonDocument Instruction(string category, string content, DateTime now) => new()
  {
    { "_id", Id() }, { "category", category }, { "content", content }, { "order", 99 }, { "projectId", BsonNull.Value }
  };
  private static async Task AssignTools(IMongoCollection<BsonDocument> agents, BsonDocument agent, IEnumerable<BsonDocument> tools, DateTime now)
  {
    var assigned = agent.GetValue("tools", new BsonArray()).AsBsonArray;
    foreach (var tool in tools)
      if (!assigned.OfType<BsonDocument>().Any(a => a.GetValue("toolId", BsonNull.Value) == tool["_id"]))
        assigned.Add(Assignment("toolId", tool["_id"], now));
    await agents.UpdateOneAsync(new BsonDocument("_id", agent["_id"]), Builders<BsonDocument>.Update.Set("tools", assigned).Set("updatedAt", now));
  }
  public Task DownAsync(IMongoMigrationContext context)
    => throw new InvalidOperationException("Rollback exige plano explicito para preservar historico e regras de revisao.");
}
