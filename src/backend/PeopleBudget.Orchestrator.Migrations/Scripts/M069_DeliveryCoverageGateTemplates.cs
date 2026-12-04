using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Semeia em <c>prompt_templates</c> as mensagens do gate de cobertura da entrega
/// (<c>delivery_coverage_gate</c>), usadas pelo hook de fim de turno e pelo
/// <c>ma-hooks track_activity end-activity</c>.
///
/// <para>O ma-hooks le o texto de <c>.ai/_shared/templates/hooks/delivery_coverage_gate/</c>, que
/// e projecao do banco (familia <c>templates</c>, DbToFile). A semente fica em
/// <c>Seed/hook-templates/</c>, fora da <c>.ai/</c>; a Sincronizacao do Ambiente grava os
/// arquivos depois desta migration. Idempotente: so insere o que falta, sem sobrescrever texto
/// editado no Portal.</para>
/// </summary>
public sealed class M069_DeliveryCoverageGateTemplates : IMigration
{
  public string Version => "1.68.0";
  public string Name => "Hooks: templates do gate de cobertura da entrega (delivery_coverage_gate)";

  /// <summary>Pasta (hook) dos templates.</summary>
  public const string Hook = "delivery_coverage_gate";

  /// <summary>Chaves semeadas, uma por arquivo .md.</summary>
  public static readonly string[] Keys =
  [
    "header", "line-pending", "line-not-located", "action-delegate", "action-self",
    "footer-not-applicable", "review-missing", "review-stale", "review-action-delegate",
    "review-action-self", "warn-loop-limit", "end-activity-refused",
    "delivery-header", "line-no-pr", "line-wrong-target", "line-not-pushed", "line-uncommitted",
    "line-pr-unverifiable", "line-base-divergent", "line-base-unknown",
  ];

  private static readonly Guid AdminUserId = new("22222222-2222-2222-2222-222222222222");

  /// <summary>Nome do template no banco, o mesmo caminho relativo a <c>.ai/</c>.</summary>
  /// <param name="key">Chave da mensagem.</param>
  public static string TemplateName(string key) => $"_shared/templates/hooks/{Hook}/{key}.md";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var templates = context.Database.GetCollection<BsonDocument>("prompt_templates");
    var now = DateTime.UtcNow;
    foreach (var key in Keys)
    {
      var name = TemplateName(key);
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
        { "content", SeedResources.ReadResourceText($"hook-template:{Hook}/{key}.md") },
        { "version", "v1" },
        { "description", $"Mensagem '{key}' do gate de cobertura da entrega (hook {Hook} e track_activity end-activity)." },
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
    var names = Keys.Select(TemplateName).ToList();
    var result = await context.Database.GetCollection<BsonDocument>("prompt_templates")
      .DeleteManyAsync(Builders<BsonDocument>.Filter.In("name", names));
    Console.WriteLine($"  [OK] {result.DeletedCount} template(s) do {Hook} removido(s).");
  }
}
