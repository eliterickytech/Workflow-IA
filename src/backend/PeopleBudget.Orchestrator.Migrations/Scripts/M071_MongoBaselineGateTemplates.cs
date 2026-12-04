using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Mensagens novas do gate de entrega (<c>delivery_coverage_gate</c>) para a linha de base MongoDB:
/// quando o diff Backend altera acesso ao MongoDB, o gate exige o parecer do MongoDbSpecialist e
/// capturas antes/depois comparaveis de cada consulta alterada. A M069 ja foi aplicada, por isso os
/// textos novos entram aqui, com o mesmo formato (semente em <c>Seed/hook-templates/</c>, projecao
/// para <c>.ai/</c> pela Sincronizacao do Ambiente). Idempotente: so insere o que falta.
/// </summary>
public sealed class M071_MongoBaselineGateTemplates : IMigration
{
  public string Version => "1.70.0";
  public string Name => "Hooks: templates da linha de base MongoDB no gate de entrega";

  /// <summary>Chaves semeadas, uma por arquivo .md.</summary>
  public static readonly string[] Keys =
  [
    "mongo-header", "mongo-line-review-missing", "mongo-line-review-pending", "mongo-line-baseline-missing",
    "mongo-line-after-missing", "mongo-line-not-comparable", "mongo-line-unverifiable", "mongo-footer",
  ];

  private static readonly Guid AdminUserId = new("22222222-2222-2222-2222-222222222222");

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var templates = context.Database.GetCollection<BsonDocument>("prompt_templates");
    var now = DateTime.UtcNow;
    foreach (var key in Keys)
    {
      var name = M069_DeliveryCoverageGateTemplates.TemplateName(key);
      if (await templates.Find(Builders<BsonDocument>.Filter.Eq("name", name)).AnyAsync())
      {
        Console.WriteLine($"  [SKIP] '{name}' ja existe.");
        continue;
      }

      await templates.InsertOneAsync(new BsonDocument
      {
        { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
        { "name", name },
        { "displayName", name },
        { "content", SeedResources.ReadResourceText($"hook-template:{M069_DeliveryCoverageGateTemplates.Hook}/{key}.md") },
        { "version", "v1" },
        { "description", $"Mensagem '{key}' da linha de base MongoDB no gate de entrega (hook {M069_DeliveryCoverageGateTemplates.Hook} e track_activity end-activity)." },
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
      Console.WriteLine($"  [OK] '{name}' inserido.");
    }
  }

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var names = Keys.Select(M069_DeliveryCoverageGateTemplates.TemplateName).ToList();
    var result = await context.Database.GetCollection<BsonDocument>("prompt_templates")
      .DeleteManyAsync(Builders<BsonDocument>.Filter.In("name", names));
    Console.WriteLine($"  [OK] {result.DeletedCount} template(s) da linha de base MongoDB removido(s).");
  }
}
