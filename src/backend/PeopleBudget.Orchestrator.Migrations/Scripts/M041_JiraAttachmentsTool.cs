using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Anexos do Jira para analise: o servidor proprio do orquestrador ganha a tool
/// <c>jira_download_attachments</c> no cadastro (o gateway so anuncia o que esta em <c>tools</c>) e a
/// skill <c>jira-connector</c> passa a dizer como listar, baixar e ler imagens, PDFs e planilhas da
/// issue. Idempotente: so acrescenta a tool que falta e regrava o texto da skill.
/// </summary>
public class M041_JiraAttachmentsTool : IMigration
{
  public string Version => "1.40.0";
  public string Name => "Jira: tool de download de anexos e skill jira-connector atualizada";

  private const string NativeMarker = "ORCHESTRATOR_NATIVE";
  private const string Tool = "jira_download_attachments";
  private const string ToolDescription = "Baixa os anexos da issue do Jira para a pasta da atividade, para analise";
  private const string Skill = "jira-connector";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var servers = context.Database.GetCollection<BsonDocument>("mcp_servers");
    var own = await servers.Find(OwnServer()).ToListAsync();
    foreach (var server in own)
    {
      var has = server.TryGetValue("tools", out var tools) && tools.IsBsonArray
        && tools.AsBsonArray.OfType<BsonDocument>().Any(t => t.GetValue("name", BsonNull.Value) == Tool);
      if (has)
      {
        Console.WriteLine($"  [SKIP] '{server.GetValue("name", "?")}' ja tem {Tool}.");
        continue;
      }

      await servers.UpdateOneAsync(
        Builders<BsonDocument>.Filter.Eq("_id", server["_id"]),
        Builders<BsonDocument>.Update
          .Push("tools", new BsonDocument
          {
            { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
            { "mcpServerId", server["_id"] },
            { "name", Tool },
            { "description", ToolDescription },
            { "isEnabled", true },
          })
          .Set("updatedAt", DateTime.UtcNow));
      Console.WriteLine($"  [OK] '{server.GetValue("name", "?")}' ganhou {Tool}.");
    }

    var skills = context.Database.GetCollection<BsonDocument>("skills");
    var content = SeedResources.ReadResourceText($"skill-content:{Skill}.SKILL.txt");
    var update = Builders<BsonDocument>.Update.Set("content", content).Set("updatedAt", DateTime.UtcNow);
    if (M014_BranchBaseByIssueType.FrontmatterDescription(content) is { } description)
      update = update.Set("description", description);
    var result = await skills.UpdateManyAsync(Builders<BsonDocument>.Filter.Eq("name", Skill), update);
    Console.WriteLine(result.MatchedCount == 0 ? $"  [SKIP] skill '{Skill}' nao existe." : $"  [OK] skill '{Skill}' atualizada.");
  }

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var servers = context.Database.GetCollection<BsonDocument>("mcp_servers");
    await servers.UpdateManyAsync(
      OwnServer(),
      Builders<BsonDocument>.Update
        .PullFilter("tools", Builders<BsonDocument>.Filter.Eq("name", Tool))
        .Set("updatedAt", DateTime.UtcNow));
    Console.WriteLine($"  [OK] {Tool} retirada. O texto anterior da skill vive no historico do git.");
  }

  /// <summary>Servidor proprio: marcador nativo e SEM a chave de ambiente. Os servidores de banco
  /// por ambiente (<c>mongodb-*</c>) tambem levam o marcador e nao servem tool de Jira.</summary>
  private static FilterDefinition<BsonDocument> OwnServer()
    => Builders<BsonDocument>.Filter.Regex("command", new BsonRegularExpression(NativeMarker, string.Empty))
       & Builders<BsonDocument>.Filter.Exists("environment.PRODUCT_DB_ENVIRONMENT", false);
}
