using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Tres ajustes de catalogo.
///
/// <para>Tools antigas do <c>azure-devops</c>: <c>wit_get_work_item</c>, <c>wit_my_work_items</c>,
/// <c>wit_create_work_item</c>, <c>wit_update_work_item</c>, <c>repo_list_pull_requests_by_repo</c>,
/// <c>repo_create_pull_request</c> e <c>build_get_builds</c> vieram do seed e nao existem no pacote
/// atual <c>@azure-devops/mcp</c>, que agrupa as operacoes por <c>action</c>. O gateway as anunciava
/// e a chamada falhava. Saem do cadastro do servidor, do catalogo de tools e das atribuicoes.</para>
///
/// <para><c>git-pr-open</c> abria o PR pela <c>repo_create_pull_request</c>; passa a usar
/// <c>repo_pull_request_write</c> com <c>action: create</c>.</para>
///
/// <para>Skill <c>microsoft-learn-docs</c> e as tools do <c>microsoft-learn</c> para Backend,
/// Frontend, Arquiteto, Devops e Revisor Backend.</para>
///
/// Idempotente.
/// </summary>
public class M052_AzureDevOpsLegacyToolsAndMicrosoftLearn : IMigration
{
  public string Version => "1.51.0";
  public string Name => "azure-devops sem tools antigas; git-pr-open pela repo_pull_request_write; skill do microsoft-learn";

  private static readonly Guid AdminUserId = new("22222222-2222-2222-2222-222222222222");

  internal static readonly string[] LegacyAzureDevOpsTools =
  [
    "wit_get_work_item", "wit_my_work_items", "wit_create_work_item", "wit_update_work_item",
    "repo_list_pull_requests_by_repo", "repo_create_pull_request", "build_get_builds",
  ];

  private const string LearnSkill = "microsoft-learn-docs";
  private const string LearnServer = "microsoft-learn";

  private static readonly string[] LearnAgents =
    ["ExpertDeveloper", "FrontendSpecialist", "SystemsArchitect", "DevopsEngineer", "CodeReviewer"];

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var servers = db.GetCollection<BsonDocument>("mcp_servers");
    var tools = db.GetCollection<BsonDocument>("tools");
    var agents = db.GetCollection<BsonDocument>("agents");
    var skills = db.GetCollection<BsonDocument>("skills");
    var now = DateTime.UtcNow;

    await RemoveLegacyAzureDevOpsToolsAsync(servers, tools, agents, now);

    var prContent = SeedResources.ReadResourceText("skill-content:git-pr-open.SKILL.txt");
    var pr = await skills.UpdateManyAsync(
      Builders<BsonDocument>.Filter.Eq("name", "git-pr-open"),
      Builders<BsonDocument>.Update
        .Set("content", prContent)
        .Set("description", FrontmatterDescription(prContent, "git-pr-open"))
        .Set("updatedAt", now));
    Console.WriteLine(pr.MatchedCount > 0 ? "  [OK] git-pr-open abre o PR pela repo_pull_request_write." : "  [SKIP] git-pr-open nao cadastrada.");

    var skillId = await UpsertLearnSkillAsync(skills, now);
    var learnToolIds = await LearnToolIdsAsync(servers, tools);

    foreach (var agentName in LearnAgents)
    {
      foreach (var agent in await agents.Find(Builders<BsonDocument>.Filter.Eq("name", agentName)).ToListAsync())
      {
        var update = new List<UpdateDefinition<BsonDocument>>();

        var hasSkill = agent.GetValue("skills", new BsonArray()).AsBsonArray.OfType<BsonDocument>()
          .Any(s => s.GetValue("skillId", BsonNull.Value) == skillId);
        if (!hasSkill)
          update.Add(Builders<BsonDocument>.Update.Push("skills", new BsonDocument
          {
            { "_id", NewId() },
            { "skillId", skillId },
            { "isActive", true },
            { "projectId", BsonNull.Value },
            { "createdAt", now },
            { "updatedAt", BsonNull.Value },
          }));

        var current = agent.GetValue("tools", new BsonArray()).AsBsonArray.OfType<BsonDocument>()
          .Select(t => t.GetValue("toolId", BsonNull.Value)).ToHashSet();
        var missing = learnToolIds.Where(id => !current.Contains(id)).Select(id => (BsonValue)new BsonDocument
        {
          { "_id", NewId() },
          { "toolId", id },
          { "isActive", true },
          { "projectId", BsonNull.Value },
          { "createdAt", now },
          { "updatedAt", BsonNull.Value },
        }).ToList();
        if (missing.Count > 0)
          update.Add(Builders<BsonDocument>.Update.PushEach("tools", missing));

        if (update.Count == 0)
          continue;

        await agents.UpdateOneAsync(
          Builders<BsonDocument>.Filter.Eq("_id", agent["_id"]),
          Builders<BsonDocument>.Update.Combine(update).Set("updatedAt", now));
        Console.WriteLine($"  [OK] {agentName}: skill {LearnSkill} e {missing.Count} tool(s) do {LearnServer}.");
      }
    }
  }

  private static async Task RemoveLegacyAzureDevOpsToolsAsync(
    IMongoCollection<BsonDocument> servers,
    IMongoCollection<BsonDocument> tools,
    IMongoCollection<BsonDocument> agents,
    DateTime now)
  {
    var server = await servers.UpdateOneAsync(
      Builders<BsonDocument>.Filter.Eq("name", "azure-devops"),
      Builders<BsonDocument>.Update
        .PullFilter("tools", Builders<BsonDocument>.Filter.In("name", LegacyAzureDevOpsTools))
        .Set("updatedAt", now));

    var filter = Builders<BsonDocument>.Filter.In("name", LegacyAzureDevOpsTools);
    var ids = (await tools.Find(filter).Project(Builders<BsonDocument>.Projection.Include("_id")).ToListAsync())
      .Select(d => d["_id"]).ToList();
    var catalog = await tools.UpdateManyAsync(
      Builders<BsonDocument>.Filter.And(filter, Builders<BsonDocument>.Filter.Ne("isActive", false)),
      Builders<BsonDocument>.Update.Set("isActive", false).Set("updatedAt", now));
    if (ids.Count > 0)
      await agents.UpdateManyAsync(
        FilterDefinition<BsonDocument>.Empty,
        Builders<BsonDocument>.Update.PullFilter("tools", Builders<BsonDocument>.Filter.In("toolId", ids)));

    Console.WriteLine(
      $"  [OK] azure-devops: tools antigas fora do cadastro ({server.ModifiedCount}), {catalog.ModifiedCount} desativada(s) no catalogo.");
  }

  private static async Task<BsonValue> UpsertLearnSkillAsync(IMongoCollection<BsonDocument> skills, DateTime now)
  {
    var content = SeedResources.ReadResourceText($"skill-content:{LearnSkill}.SKILL.txt");
    var description = FrontmatterDescription(content, LearnSkill);
    var existing = await skills.Find(Builders<BsonDocument>.Filter.Eq("name", LearnSkill)).FirstOrDefaultAsync();
    if (existing is not null)
    {
      await skills.UpdateOneAsync(
        Builders<BsonDocument>.Filter.Eq("_id", existing["_id"]),
        Builders<BsonDocument>.Update.Set("content", content).Set("description", description).Set("updatedAt", now));
      Console.WriteLine($"  [OK] skill '{LearnSkill}' ja existia; conteudo atualizado.");
      return existing["_id"];
    }

    var id = NewId();
    await skills.InsertOneAsync(new BsonDocument
    {
      { "_id", id },
      { "name", LearnSkill },
      { "displayName", "Microsoft Learn (MCP)" },
      { "description", description },
      { "category", "Knowledge" },
      { "content", content },
      { "mCPServerName", BsonNull.Value },
      { "mCPToolName", BsonNull.Value },
      { "autoInvoke", false },
      { "isReadOnly", false },
      { "isActive", true },
      { "requires", new BsonArray() },
      { "projectId", BsonNull.Value },
      { "createdAt", now },
      { "createdBy", new BsonBinaryData(AdminUserId, GuidRepresentation.CSharpLegacy) },
      { "updatedAt", now },
      { "provenance", BsonNull.Value },
      { "parameters", new BsonArray() },
    });
    Console.WriteLine($"  [OK] skill '{LearnSkill}' criada.");
    return id;
  }

  /// <summary>Ids das tools do microsoft-learn no catalogo; cria a que faltar, com a descricao do servidor.</summary>
  private static async Task<List<BsonValue>> LearnToolIdsAsync(
    IMongoCollection<BsonDocument> servers, IMongoCollection<BsonDocument> tools)
  {
    var server = await servers.Find(Builders<BsonDocument>.Filter.Eq("name", LearnServer)).FirstOrDefaultAsync();
    if (server is null)
    {
      Console.WriteLine($"  [SKIP] servidor {LearnServer} nao cadastrado.");
      return [];
    }

    var ids = new List<BsonValue>();
    foreach (var tool in server.GetValue("tools", new BsonArray()).AsBsonArray.OfType<BsonDocument>())
    {
      var name = tool.GetValue("name", BsonNull.Value);
      if (!name.IsString || !tool.GetValue("isEnabled", true).ToBoolean())
        continue;

      var existing = await tools.Find(Builders<BsonDocument>.Filter.Eq("name", name.AsString)).FirstOrDefaultAsync();
      if (existing is not null)
      {
        ids.Add(existing["_id"]);
        continue;
      }

      var id = NewId();
      var description = tool.GetValue("description", BsonNull.Value);
      var now = DateTime.UtcNow;
      await tools.InsertOneAsync(new BsonDocument
      {
        { "_id", id },
        { "name", name.AsString },
        { "displayName", name.AsString },
        { "content", description.IsString ? description.AsString : string.Empty },
        { "whenToUse", string.Empty },
        { "example", string.Empty },
        { "createdBy", new BsonBinaryData(AdminUserId, GuidRepresentation.CSharpLegacy) },
        { "updatedBy", BsonNull.Value },
        { "isActive", true },
        { "projectId", BsonNull.Value },
        { "createdAt", now },
        { "updatedAt", now },
      });
      ids.Add(id);
    }

    return ids;
  }

  private static BsonBinaryData NewId() => new(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);

  private static string FrontmatterDescription(string content, string fallback)
  {
    foreach (var line in content.Split('\n'))
    {
      var trimmed = line.Trim();
      if (trimmed.StartsWith("description:", StringComparison.Ordinal))
        return trimmed["description:".Length..].Trim().Trim('"');
    }
    return fallback;
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] sem volta: as tools antigas nao existem no pacote atual.");
    return Task.CompletedTask;
  }
}
