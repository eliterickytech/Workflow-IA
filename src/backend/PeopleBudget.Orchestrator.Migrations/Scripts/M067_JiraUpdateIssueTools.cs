using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Paridade Portal x harness no Jira: o Portal grava a descricao da issue ao publicar o refinamento,
/// mas nenhum agente tinha tool para isso, e a sessao do harness respondia que "nao tinha ferramenta".
/// Cadastra <c>jira_update_issue</c> (resumo/descricao) e <c>jira_update_comment</c> no servidor proprio,
/// no catalogo de tools e nos agentes que ja comentam no Jira, e atualiza a skill <c>jira-connector</c>.
/// Idempotente: so acrescenta o que falta.
/// </summary>
public sealed class M067_JiraUpdateIssueTools : IMigration
{
  public string Version => "1.66.0";
  public string Name => "Jira: tools jira_update_issue e jira_update_comment (paridade Portal x harness)";

  private const string NativeMarker = "ORCHESTRATOR_NATIVE";
  private const string Skill = "jira-connector";

  private static readonly (string Name, string Description)[] Tools =
  [
    ("jira_update_issue", "Atualiza resumo e descricao de uma issue do Jira"),
    ("jira_update_comment", "Edita um comentario existente de uma issue do Jira"),
  ];

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var now = DateTime.UtcNow;

    var servers = db.GetCollection<BsonDocument>("mcp_servers");
    foreach (var server in await servers.Find(OwnServer()).ToListAsync())
    {
      var entries = server.GetValue("tools", new BsonArray()).AsBsonArray;
      var added = 0;
      foreach (var (name, description) in Tools)
      {
        if (entries.OfType<BsonDocument>().Any(t => t.GetValue("name", string.Empty) == name)) continue;
        entries.Add(new BsonDocument
        {
          { "_id", M062_DbScripts.Id() }, { "mcpServerId", server["_id"] }, { "name", name },
          { "description", description }, { "isEnabled", true },
        });
        added++;
      }
      if (added == 0) continue;
      await servers.UpdateOneAsync(new BsonDocument("_id", server["_id"]),
        Builders<BsonDocument>.Update.Set("tools", entries).Set("updatedAt", now));
      Console.WriteLine($"  [OK] '{server.GetValue("name", "?")}' ganhou {added} tool(s) de escrita no Jira.");
    }

    var tools = db.GetCollection<BsonDocument>("tools");
    foreach (var (name, description) in Tools)
      await tools.UpdateOneAsync(new BsonDocument("name", name), Builders<BsonDocument>.Update
        .SetOnInsert("_id", M062_DbScripts.Id()).SetOnInsert("name", name).SetOnInsert("displayName", name)
        .SetOnInsert("content", $"Jira: {description}. Credencial do usuario cadastrada no Portal.")
        .SetOnInsert("whenToUse", string.Empty).SetOnInsert("example", string.Empty)
        .SetOnInsert("createdBy", M062_DbScripts.Id(M062_DbScripts.SystemUser)).SetOnInsert("projectId", BsonNull.Value)
        .SetOnInsert("createdAt", now).SetOnInsert("isActive", true),
        new UpdateOptions { IsUpsert = true });

    var comment = await tools.Find(new BsonDocument("name", "jira_create_comment")).FirstOrDefaultAsync();
    var newIds = (await tools.Find(Builders<BsonDocument>.Filter.In("name", Tools.Select(t => t.Name))).ToListAsync())
      .Select(t => t["_id"]).ToList();
    if (comment is not null)
    {
      var agents = db.GetCollection<BsonDocument>("agents");
      var holders = await agents.Find(Builders<BsonDocument>.Filter.ElemMatch<BsonDocument>("tools",
        new BsonDocument("toolId", comment["_id"]))).ToListAsync();
      foreach (var agent in holders)
      {
        var assigned = agent.GetValue("tools", new BsonArray()).AsBsonArray;
        var source = assigned.OfType<BsonDocument>().First(a => a.GetValue("toolId", BsonNull.Value) == comment["_id"]);
        foreach (var id in newIds.Where(id => !assigned.OfType<BsonDocument>().Any(a => a.GetValue("toolId", BsonNull.Value) == id)))
          assigned.Add(new BsonDocument
          {
            { "_id", M062_DbScripts.Id() }, { "toolId", id }, { "isActive", true },
            { "projectId", source.GetValue("projectId", BsonNull.Value) }, { "createdAt", now }, { "updatedAt", BsonNull.Value },
          });
        await agents.UpdateOneAsync(new BsonDocument("_id", agent["_id"]),
          Builders<BsonDocument>.Update.Set("tools", assigned).Set("updatedAt", now));
      }
      Console.WriteLine($"  [OK] {holders.Count} agente(s) que comentam no Jira receberam as tools de atualizacao.");
    }

    var content = SeedResources.ReadResourceText($"skill-content:{Skill}.SKILL.txt");
    var update = Builders<BsonDocument>.Update.Set("content", content).Set("updatedAt", now);
    if (M014_BranchBaseByIssueType.FrontmatterDescription(content) is { } skillDescription)
      update = update.Set("description", skillDescription);
    var result = await db.GetCollection<BsonDocument>("skills").UpdateManyAsync(new BsonDocument("name", Skill), update);
    Console.WriteLine(result.MatchedCount == 0 ? $"  [SKIP] skill '{Skill}' nao existe." : $"  [OK] skill '{Skill}' atualizada.");
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] sem volta: retirar a tool devolveria o harness a 'nao tenho ferramenta'.");
    return Task.CompletedTask;
  }

  private static FilterDefinition<BsonDocument> OwnServer()
    => Builders<BsonDocument>.Filter.Regex("command", new BsonRegularExpression(NativeMarker, string.Empty))
       & Builders<BsonDocument>.Filter.Exists("environment.PRODUCT_DB_ENVIRONMENT", false);
}
