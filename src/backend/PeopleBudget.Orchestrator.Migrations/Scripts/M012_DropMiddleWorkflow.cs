using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Remove o workflow <c>middle</c> e a skill <c>workflow-middle</c>.
///
/// O <c>middle</c> era o <c>Basico</c> com uma etapa extra do arquiteto para criar a branch. O
/// <c>SDD - Fullstack</c> cobre esse caminho com os mesmos agentes e gates em todas as etapas, e o
/// operador decidiu nao manter dois fluxos para o mesmo trabalho. Nenhuma atividade ou execucao
/// referencia o <c>middle</c>; por seguranca a migration confere antes de apagar e, se houver
/// referencia, reaponta para o <c>SDD - Fullstack</c> em vez de perder o vinculo.
///
/// Idempotente: so apaga o que ainda existe. As projecoes em disco (<c>.ai/&lt;slug&gt;/skills/
/// workflow-middle</c>) saem no proximo Prune ou Sincronizacao do Ambiente.
/// </summary>
public class M012_DropMiddleWorkflow : IMigration
{
  public string Version => "1.11.0";
  public string Name => "Workflows: remove o middle e a skill workflow-middle (coberto pelo SDD - Fullstack)";

  private const string MiddleName = "middle";
  private const string TargetName = "SDD - Fullstack";
  private const string SkillName = "workflow-middle";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var workflows = db.GetCollection<BsonDocument>("workflows");

    var middle = await workflows.Find(Builders<BsonDocument>.Filter.Eq("name", MiddleName)).FirstOrDefaultAsync();
    if (middle is null)
    {
      Console.WriteLine("  [SKIP] workflow 'middle' nao existe.");
    }
    else
    {
      var target = await workflows.Find(Builders<BsonDocument>.Filter.Eq("name", TargetName)).FirstOrDefaultAsync();
      foreach (var collection in new[] { "activities", "executions", "rag_execution_memories" })
      {
        var filter = Builders<BsonDocument>.Filter.Eq("workflowId", middle["_id"]);
        var count = await db.GetCollection<BsonDocument>(collection).CountDocumentsAsync(filter);
        if (count == 0) continue;

        if (target is null)
          throw new InvalidOperationException(
            $"{count} documento(s) em '{collection}' referenciam o workflow 'middle' e o '{TargetName}' nao existe para recebe-los.");

        var update = Builders<BsonDocument>.Update.Set("workflowId", target["_id"]);
        if (collection == "executions")
          update = update.Set("workflowName", target.GetValue("name", TargetName));
        await db.GetCollection<BsonDocument>(collection).UpdateManyAsync(filter, update);
        Console.WriteLine($"  [OK] {count} documento(s) em '{collection}' reapontado(s) do 'middle' para '{TargetName}'.");
      }

      await workflows.DeleteOneAsync(Builders<BsonDocument>.Filter.Eq("_id", middle["_id"]));
      Console.WriteLine("  [OK] workflow 'middle' removido.");
    }

    var skills = db.GetCollection<BsonDocument>("skills");
    var removed = await skills.DeleteManyAsync(Builders<BsonDocument>.Filter.Eq("name", SkillName));
    Console.WriteLine(removed.DeletedCount == 0
      ? $"  [SKIP] skill '{SkillName}' nao existe."
      : $"  [OK] skill '{SkillName}' removida ({removed.DeletedCount}).");
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] o workflow 'middle' nao e recriado; a carga inicial (M002) nao o traz mais.");
    return Task.CompletedTask;
  }
}
