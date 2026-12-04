using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Texto do "Sim" da pergunta do harness: o <c>harness on</c> passou a reiniciar o ambiente sempre.
///
/// O <c>start-workflow-ai</c> derruba os servicos que estiverem de pe, republica o <c>ma-hooks</c>
/// e sobe tudo do codigo atual, e o <c>harness on</c> nao pula mais a subida quando a API
/// responde. O passo 0 do AGENTS.md e o template <c>context-harness</c> ainda diziam "sobe se nao
/// estiver no ar". Esta migration troca os dois pelo texto embutido.
///
/// Idempotente. Os documentos de projeto sao re-renderizados quando a API sobe. A M021 tirou a
/// subida de dentro do <c>harness on</c>; o texto embutido e sempre o mais recente.
/// </summary>
public class M020_HarnessOnAlwaysRestarts : IMigration
{
  public string Version => "1.19.0";
  public string Name => "Harness: o Sim reinicia o ambiente sempre (AGENTS.md e context-harness)";

  private const string TemplateName = "_shared/templates/hooks/session_context/context-harness.md";
  private const string Resource = "hook-template:session_context/context-harness.md";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;

    var template = SeedResources.ReadText("AGENTS.template.md");
    var shared = Builders<BsonDocument>.Filter.And(
      Builders<BsonDocument>.Filter.Eq("projectId", BsonNull.Value),
      Builders<BsonDocument>.Filter.Eq("fileName", "AGENTS.md"));
    var result = await db.GetCollection<BsonDocument>("bootstrap_documents").UpdateOneAsync(shared,
      Builders<BsonDocument>.Update.Set("template", template).Set("updatedAt", DateTime.UtcNow));
    Console.WriteLine(result.MatchedCount == 0
      ? "  [SKIP] modelo compartilhado do AGENTS.md ausente (rode a M005)."
      : $"  [OK] modelo compartilhado do AGENTS.md substituido ({template.Length} caracteres).");

    var updated = await db.GetCollection<BsonDocument>("prompt_templates").UpdateOneAsync(
      Builders<BsonDocument>.Filter.Eq("name", TemplateName),
      Builders<BsonDocument>.Update.Set("content", SeedResources.ReadResourceText(Resource)).Set("updatedAt", DateTime.UtcNow));
    Console.WriteLine(updated.MatchedCount == 0
      ? $"  [SKIP] template '{TemplateName}' ausente (rode a M019)."
      : $"  [OK] template '{TemplateName}' atualizado.");
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] o texto anterior nao e restaurado; ele vive no historico do git.");
    return Task.CompletedTask;
  }
}
