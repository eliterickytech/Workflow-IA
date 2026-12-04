using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Skills de Jira e de PR deixam de ler credencial e URL do ambiente da maquina.
///
/// <para><c>jira-connector</c> e <c>weekly-leader-report</c> chamavam a REST do Jira com
/// <c>JIRA_HOST</c>/<c>JIRA_API_TOKEN</c>; as skills de descricao de PR montavam o link da ISSUE com
/// <c>JIRA_HOST</c>; a <c>git-pr-open</c> lia o token de <c>~/.peoplebudget/sessions</c>, a URL de
/// <c>PEOPLEBUDGET_BASE_URL</c> e abria o PR com <c>az</c> CLI, que depende de
/// <c>AZURE_DEVOPS_EXT_PAT</c> ou <c>az login</c>. Com variavel antiga na maquina, a skill agia com
/// ela mesmo que o cadastro estivesse diferente. Agora tudo passa pelas tools do gateway, que usam
/// a credencial do usuario no banco.</para>
///
/// <para>O servidor proprio do orquestrador ganha as tools novas no cadastro (o gateway so anuncia
/// o que esta em <c>tools</c>): <c>jira_get_myself</c>, <c>jira_get_worklogs</c>,
/// <c>jira_create_worklog</c>, <c>jira_get_transitions</c>, <c>jira_update_status</c>,
/// <c>jira_create_issue</c>, <c>jira_weekly_report</c> e <c>devops_pr_context</c>. Idempotente:
/// so acrescenta tool que ainda nao esta no cadastro e regrava o texto das cinco skills.</para>
/// </summary>
public class M039_SkillsCredentialFromDatabase : IMigration
{
  public string Version => "1.38.0";
  public string Name => "Skills de Jira e PR usam as tools do gateway em vez de variavel de ambiente";

  private const string NativeMarker = "ORCHESTRATOR_NATIVE";

  private static readonly string[] Skills =
  [
    "jira-connector", "weekly-leader-report", "backend-pr-description", "frontend-pr-description", "git-pr-open",
  ];

  internal static readonly (string Name, string Description)[] NewTools =
  [
    ("jira_get_myself", "Usuario do Jira dono da credencial cadastrada"),
    ("jira_get_worklogs", "Lista os apontamentos de horas de uma issue do Jira"),
    ("jira_create_worklog", "Lanca horas em uma issue do Jira"),
    ("jira_get_transitions", "Lista as transicoes de status disponiveis para uma issue do Jira"),
    ("jira_update_status", "Muda o status de uma issue do Jira pela transicao informada"),
    ("jira_create_issue", "Cria uma issue no Jira"),
    ("jira_weekly_report", "Relatorio semanal do usuario a partir do Jira, renderizado no template da skill"),
    ("devops_pr_context", "Contexto de Pull Request do Azure DevOps de um repositorio, lido do cadastro"),
  ];

  public async Task UpAsync(IMongoMigrationContext context)
  {
    await AddToolsAsync(context.Database.GetCollection<BsonDocument>("mcp_servers"));
    await UpdateSkillsAsync(context.Database.GetCollection<BsonDocument>("skills"));
  }

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var servers = context.Database.GetCollection<BsonDocument>("mcp_servers");
    var names = new BsonArray(NewTools.Select(t => t.Name));
    var result = await servers.UpdateManyAsync(
      OwnServer(),
      Builders<BsonDocument>.Update
        .PullFilter("tools", Builders<BsonDocument>.Filter.In("name", names))
        .Set("updatedAt", DateTime.UtcNow));
    Console.WriteLine($"  [OK] tools novas retiradas de {result.ModifiedCount} cadastro(s). O texto anterior das skills vive no historico do git.");
  }

  private static async Task AddToolsAsync(IMongoCollection<BsonDocument> servers)
  {
    var own = await servers.Find(OwnServer()).ToListAsync();
    if (own.Count == 0)
    {
      Console.WriteLine("  [SKIP] servidor proprio do orquestrador nao cadastrado.");
      return;
    }

    foreach (var server in own)
    {
      var existing = server.TryGetValue("tools", out var tools) && tools.IsBsonArray
        ? tools.AsBsonArray.OfType<BsonDocument>()
          .Select(t => t.GetValue("name", BsonNull.Value))
          .Where(n => n.IsString)
          .Select(n => n.AsString)
          .ToHashSet(StringComparer.Ordinal)
        : new HashSet<string>(StringComparer.Ordinal);

      var missing = NewTools
        .Where(t => !existing.Contains(t.Name))
        .Select(t => new BsonDocument
        {
          { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
          { "mcpServerId", server["_id"] },
          { "name", t.Name },
          { "description", t.Description },
          { "isEnabled", true },
        })
        .ToList();

      if (missing.Count == 0)
      {
        Console.WriteLine($"  [SKIP] '{server.GetValue("name", "?")}' ja tem as tools novas.");
        continue;
      }

      await servers.UpdateOneAsync(
        Builders<BsonDocument>.Filter.Eq("_id", server["_id"]),
        Builders<BsonDocument>.Update
          .PushEach("tools", missing)
          .Set("updatedAt", DateTime.UtcNow));
      Console.WriteLine($"  [OK] '{server.GetValue("name", "?")}' ganhou {missing.Count} tool(s).");
    }
  }

  private static async Task UpdateSkillsAsync(IMongoCollection<BsonDocument> skills)
  {
    foreach (var name in Skills)
    {
      var content = SeedResources.ReadResourceText($"skill-content:{name}.SKILL.txt");
      var update = Builders<BsonDocument>.Update
        .Set("content", content)
        .Set("updatedAt", DateTime.UtcNow);

      var description = M014_BranchBaseByIssueType.FrontmatterDescription(content);
      if (description is not null)
        update = update.Set("description", description);

      var result = await skills.UpdateManyAsync(Builders<BsonDocument>.Filter.Eq("name", name), update);
      Console.WriteLine(result.MatchedCount == 0
        ? $"  [SKIP] skill '{name}' nao existe."
        : $"  [OK] skill '{name}' atualizada ({content.Length} caracteres).");
    }
  }

  private static FilterDefinition<BsonDocument> OwnServer()
    => Builders<BsonDocument>.Filter.Regex("command", new BsonRegularExpression(NativeMarker, string.Empty));
}
