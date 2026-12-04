using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Uma skill por MCP, no formato da <c>jira-connector</c>: diz qual tool do servidor usar para cada
/// tarefa e de onde vem a credencial. A skill orienta; quem chama o servico e o MCP, pelo gateway,
/// com a credencial lida do banco.
///
/// <list type="bullet">
/// <item>Novas: <c>azure-devops-connector</c>, <c>drawio-diagrams</c>, <c>markitdown-converter</c>,
/// <c>figma-design</c>, <c>playwright-browser</c> e <c>product-database-query</c>.</item>
/// <item><c>linear-connector</c> passa a usar o MCP <c>linear</c>: lia o token de variavel de
/// ambiente e chamava o GraphQL direto.</item>
/// <item><c>devops-azure-gitflow</c> passa a apontar para a <c>azure-devops-connector</c>.</item>
/// </list>
///
/// Atribuicao pelo mesmo mapa da <see cref="M048_AgentsKnowMcpTools"/>, mais a
/// <c>jira-connector</c> para quem conhece o orchestrator. Skill existente tem o conteudo
/// atualizado; atribuicao existente nao e duplicada. Idempotente.
/// </summary>
public class M051_McpSkills : IMigration
{
  public string Version => "1.50.0";
  public string Name => "Skills dos MCPs (Azure DevOps, drawio, markitdown, Figma, Playwright, banco do produto)";

  private static readonly Guid AdminUserId = new("22222222-2222-2222-2222-222222222222");

  private sealed record SkillSeed(string Name, string DisplayName, string Category, string[] Requires, string Server);

  private static readonly SkillSeed[] Skills =
  [
    new("azure-devops-connector", "Azure DevOps (MCP)", "DevOps", ["repository:azuredevops"], "azure-devops"),
    new("drawio-diagrams", "Diagramas draw.io (MCP)", "Documentation", [], "drawio"),
    new("markitdown-converter", "Documentos para Markdown (MCP)", "Knowledge", [], "markitdown"),
    new("figma-design", "Figma (MCP)", "Knowledge", [], "figma"),
    new("playwright-browser", "Navegador Playwright (MCP)", "CodeExecution", [], "playwright"),
    new("product-database-query", "Banco do produto por ambiente (MCP)", "Database", [], "mongodb-dev"),
  ];

  /// <summary>Skills ja cadastradas que trocam de conteudo.</summary>
  private static readonly string[] Rewritten = ["linear-connector", "devops-azure-gitflow"];

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var skills = db.GetCollection<BsonDocument>("skills");
    var agents = db.GetCollection<BsonDocument>("agents");
    var now = DateTime.UtcNow;

    var idsBySkill = new Dictionary<string, BsonValue>(StringComparer.Ordinal);
    foreach (var seed in Skills)
      idsBySkill[seed.Name] = await UpsertAsync(skills, seed, now);

    foreach (var name in Rewritten)
    {
      var content = SeedResources.ReadResourceText($"skill-content:{name}.SKILL.txt");
      var result = await skills.UpdateManyAsync(
        Builders<BsonDocument>.Filter.Eq("name", name),
        Builders<BsonDocument>.Update
          .Set("content", content)
          .Set("description", FrontmatterDescription(content, name))
          .Set("updatedAt", now));
      Console.WriteLine(result.MatchedCount > 0 ? $"  [OK] skill '{name}' atualizada." : $"  [SKIP] skill '{name}' nao cadastrada.");
    }

    var jira = await skills.Find(Builders<BsonDocument>.Filter.Eq("name", "jira-connector")).FirstOrDefaultAsync();
    if (jira is not null)
      idsBySkill["jira-connector"] = jira["_id"];

    var serverBySkill = Skills.ToDictionary(s => s.Name, s => s.Server);
    serverBySkill["jira-connector"] = "orchestrator";

    foreach (var (skillName, skillId) in idsBySkill)
    {
      var agentNames = M048_AgentsKnowMcpTools.AgentsByServer[serverBySkill[skillName]];
      foreach (var agentName in agentNames)
        await AssignAsync(agents, agentName, skillName, skillId, now);
    }
  }

  private static async Task<BsonValue> UpsertAsync(IMongoCollection<BsonDocument> skills, SkillSeed seed, DateTime now)
  {
    var content = SeedResources.ReadResourceText($"skill-content:{seed.Name}.SKILL.txt");
    var description = FrontmatterDescription(content, seed.Name);
    var existing = await skills.Find(Builders<BsonDocument>.Filter.Eq("name", seed.Name)).FirstOrDefaultAsync();
    if (existing is not null)
    {
      await skills.UpdateOneAsync(
        Builders<BsonDocument>.Filter.Eq("_id", existing["_id"]),
        Builders<BsonDocument>.Update.Set("content", content).Set("description", description).Set("updatedAt", now));
      Console.WriteLine($"  [OK] skill '{seed.Name}' ja existia; conteudo atualizado.");
      return existing["_id"];
    }

    var id = new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);
    await skills.InsertOneAsync(new BsonDocument
    {
      { "_id", id },
      { "name", seed.Name },
      { "displayName", seed.DisplayName },
      { "description", description },
      { "category", seed.Category },
      { "content", content },
      { "mCPServerName", BsonNull.Value },
      { "mCPToolName", BsonNull.Value },
      { "autoInvoke", false },
      { "isReadOnly", false },
      { "isActive", true },
      { "requires", new BsonArray(seed.Requires) },
      { "projectId", BsonNull.Value },
      { "createdAt", now },
      { "createdBy", new BsonBinaryData(AdminUserId, GuidRepresentation.CSharpLegacy) },
      { "updatedAt", now },
      { "provenance", BsonNull.Value },
      { "parameters", new BsonArray() },
    });
    Console.WriteLine($"  [OK] skill '{seed.Name}' criada.");
    return id;
  }

  private static async Task AssignAsync(
    IMongoCollection<BsonDocument> agents, string agentName, string skillName, BsonValue skillId, DateTime now)
  {
    var docs = await agents.Find(Builders<BsonDocument>.Filter.Eq("name", agentName)).ToListAsync();
    foreach (var agent in docs)
    {
      var assigned = agent.TryGetValue("skills", out var list) && list is BsonArray array
        && array.OfType<BsonDocument>().Any(s => s.GetValue("skillId", BsonNull.Value) == skillId);
      if (assigned)
        continue;

      await agents.UpdateOneAsync(
        Builders<BsonDocument>.Filter.Eq("_id", agent["_id"]),
        Builders<BsonDocument>.Update.Push("skills", new BsonDocument
        {
          { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
          { "skillId", skillId },
          { "isActive", true },
          { "projectId", BsonNull.Value },
          { "createdAt", now },
          { "updatedAt", BsonNull.Value },
        }).Set("updatedAt", now));
      Console.WriteLine($"  [OK] {agentName} recebeu '{skillName}'.");
    }
  }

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

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var names = Skills.Select(s => s.Name).ToList();
    var skills = context.Database.GetCollection<BsonDocument>("skills");
    var ids = (await skills.Find(Builders<BsonDocument>.Filter.In("name", names)).ToListAsync()).Select(d => d["_id"]).ToList();
    await context.Database.GetCollection<BsonDocument>("agents").UpdateManyAsync(
      FilterDefinition<BsonDocument>.Empty,
      Builders<BsonDocument>.Update.PullFilter("skills", Builders<BsonDocument>.Filter.In("skillId", ids)));
    await skills.DeleteManyAsync(Builders<BsonDocument>.Filter.In("name", names));
    Console.WriteLine("  [OK] skills dos MCPs removidas (linear-connector e devops-azure-gitflow ficam como estao).");
  }
}
