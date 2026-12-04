using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Semeia em <c>prompt_templates</c> a mensagem do guardrail <c>mcp_gateway_only</c>.
///
/// O guardrail bloqueia tool MCP de servidor que nao vem do gateway da API e carrega a mensagem
/// <c>block-foreign</c> do disco. O disco e projecao do banco (familia <c>templates</c>,
/// DbToFile): sem o registro, o arquivo versionado apareceria como remocao pendente e um Prune
/// o apagaria. Idempotente: so insere quando ausente.
/// </summary>
public class M017_SeedMcpGatewayOnlyTemplate : IMigration
{
  public string Version => "1.16.0";
  public string Name => "Hooks: template block-foreign do mcp_gateway_only no banco";

  private const string TemplateName = "_shared/templates/hooks/mcp_gateway_only/block-foreign.md";
  private const string Resource = "hook-template:mcp_gateway_only/block-foreign.md";
  private static readonly Guid AdminUserId = new("22222222-2222-2222-2222-222222222222");

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var templates = context.Database.GetCollection<BsonDocument>("prompt_templates");
    var exists = await templates.Find(Builders<BsonDocument>.Filter.Eq("name", TemplateName)).AnyAsync();
    if (exists)
    {
      Console.WriteLine($"  [SKIP] '{TemplateName}' ja existe.");
      return;
    }

    var now = DateTime.UtcNow;
    await templates.InsertOneAsync(new BsonDocument
    {
      { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
      { "name", TemplateName },
      { "displayName", TemplateName },
      { "content", SeedResources.ReadResourceText(Resource) },
      { "version", "v1" },
      { "description", "Mensagem do hook mcp_gateway_only quando a tool MCP e de servidor que nao vem do gateway." },
      { "groupBy", "file-template" },
      { "tooltip", "" },
      { "createdBy", new BsonBinaryData(AdminUserId, GuidRepresentation.CSharpLegacy) },
      { "updatedBy", BsonNull.Value },
      { "isActive", true },
      { "projectId", BsonNull.Value },
      { "createdAt", now },
      { "updatedAt", now },
      { "provenance", BsonNull.Value },
    });

    Console.WriteLine($"  [OK] '{TemplateName}' inserido.");
  }

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var result = await context.Database.GetCollection<BsonDocument>("prompt_templates")
      .DeleteOneAsync(Builders<BsonDocument>.Filter.Eq("name", TemplateName));
    Console.WriteLine(result.DeletedCount == 1 ? $"  [OK] '{TemplateName}' removido." : "  [SKIP] nada a remover.");
  }
}
