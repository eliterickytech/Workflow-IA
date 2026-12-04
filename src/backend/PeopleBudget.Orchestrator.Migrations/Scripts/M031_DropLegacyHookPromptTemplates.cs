using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Modelos de prompt: sai a copia antiga das mensagens dos hooks (grupo <c>Hooks</c>).
///
/// As mensagens dos hooks apareciam duas vezes na tela Modelos de Prompt: como
/// <c>hooks/{hook}/{chave}</c> no grupo <c>Hooks</c> e como
/// <c>_shared/templates/hooks/{hook}/{chave}.md</c> no grupo <c>file-template</c>. So a segunda
/// vale: a familia <c>templates</c> da Sincronizacao do Ambiente (DbToFile) a grava em
/// <c>.ai/_shared/templates/hooks/</c>, que e de onde o <c>ma-hooks</c> le
/// (<c>FileMessageTemplates</c>). Nenhum codigo le <c>hooks/{hook}/{chave}</c> e nenhuma familia
/// de sync olha o grupo <c>Hooks</c>, entao editar ali nao mudava nada. Das 29 copias, 23 eram
/// iguais a versao em uso, 2 estavam desatualizadas (<c>check_workspace/context-wrong-workspace</c>
/// e <c>workflow_trigger_gate/context-gate</c>) e 4 eram de mensagens de hooks ja removidos
/// (<c>execution_state_sync/context-divergence</c>, <c>session_end_closure/context-open-step</c>,
/// <c>session_end_closure/telemetry-open-step</c>, <c>workflow_step_close/context-step-open</c>).
///
/// <para>Remove so o que e compartilhado, do grupo <c>Hooks</c> e com nome
/// <c>hooks/{hook}/{chave}</c>. Idempotente: rodar de novo nao acha nada. O Down nao recria: o
/// texto em uso continua em <c>_shared/templates/hooks/</c>.</para>
/// </summary>
public class M031_DropLegacyHookPromptTemplates : IMigration
{
  public string Version => "1.30.0";
  public string Name => "Modelos de prompt: remove a copia antiga das mensagens dos hooks (grupo Hooks)";

  private const string LegacyGroup = "Hooks";
  private const string LegacyNamePattern = "^hooks/[^/]+/[^/]+$";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var templates = context.Database.GetCollection<BsonDocument>("prompt_templates");
    var filter = LegacyFilter();

    var names = await templates.Find(filter)
      .Project(Builders<BsonDocument>.Projection.Include("name"))
      .ToListAsync();
    if (names.Count == 0)
    {
      Console.WriteLine("  [SKIP] nenhuma copia antiga de mensagem de hook em prompt_templates.");
      return;
    }

    var removed = await templates.DeleteManyAsync(filter);
    foreach (var doc in names.OrderBy(d => d.GetValue("name", "").AsString, StringComparer.Ordinal))
      Console.WriteLine($"  [DEL] {doc.GetValue("name", "").AsString}");
    Console.WriteLine($"  [OK] {removed.DeletedCount} copia(s) antiga(s) removida(s); vale _shared/templates/hooks/.");
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] as copias antigas nao sao recriadas: o texto em uso esta em _shared/templates/hooks/.");
    return Task.CompletedTask;
  }

  private static FilterDefinition<BsonDocument> LegacyFilter()
  {
    var f = Builders<BsonDocument>.Filter;
    return f.And(
      f.Eq("groupBy", LegacyGroup),
      f.Regex("name", new BsonRegularExpression(LegacyNamePattern)),
      f.Or(f.Exists("projectId", false), f.Eq("projectId", BsonNull.Value)));
  }
}
