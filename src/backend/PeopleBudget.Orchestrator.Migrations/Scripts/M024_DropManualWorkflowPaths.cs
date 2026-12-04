using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Remove os caminhos em que um workflow rodava fora do MAF.
///
/// Workflow executa no MAF: o grafo do banco vira <c>WorkflowBuilder</c>, cada step roda,
/// grava o rastro e para nos gates. Em paralelo existiam as skills <c>workflow-basic</c> e
/// <c>workflow-sdd-simple</c>, um manual em texto para o modelo da CLI conduzir o fluxo sozinho,
/// registrando o step em que estava por <c>track_activity start-step/end-step</c>. Era uma copia
/// do motor escrita a mao, ja divergente do banco (o <c>basic</c> tinha 5 etapas na skill e 2
/// no grafo), e o modelo podia segui-la ou nao.
///
/// Apaga as duas skills (e a atribuicao delas a agentes), os templates dos hooks que so existiam
/// para o registro manual de step (<c>workflow_step_close</c>, <c>session_end_closure</c> e o
/// aviso de divergencia do <c>execution_state_sync</c>) e atualiza os textos que mandavam usar a
/// skill: o passo 3 do AGENTS.md, o PROJECT.md e os templates <c>context-gate</c> e
/// <c>context-wrong-workspace</c>. O texto das skills apagadas nao e restaurado pelo Down.
/// </summary>
public class M024_DropManualWorkflowPaths : IMigration
{
  public string Version => "1.23.0";
  public string Name => "Workflow so pelo MAF: remove as skills de orquestracao e o registro manual de step";

  private static readonly string[] OrchestrationSkills = ["workflow-basic", "workflow-sdd-simple"];

  private static readonly string[] RemovedTemplatePrefixes =
  [
    "_shared/templates/hooks/workflow_step_close/",
    "_shared/templates/hooks/session_end_closure/",
  ];

  private const string DivergenceTemplate = "_shared/templates/hooks/execution_state_sync/context-divergence.md";

  private static readonly (string Name, string Resource)[] UpdatedTemplates =
  [
    ("_shared/templates/hooks/workflow_trigger_gate/context-gate.md", "hook-template:workflow_trigger_gate/context-gate.md"),
    ("_shared/templates/hooks/check_workspace/context-wrong-workspace.md", "hook-template:check_workspace/context-wrong-workspace.md"),
  ];

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var now = DateTime.UtcNow;

    var skills = db.GetCollection<BsonDocument>("skills");
    var agents = db.GetCollection<BsonDocument>("agents");
    foreach (var skill in await skills.Find(Builders<BsonDocument>.Filter.In("name", OrchestrationSkills)).ToListAsync())
    {
      var pulled = await agents.UpdateManyAsync(
        Builders<BsonDocument>.Filter.ElemMatch<BsonDocument>("skills", Builders<BsonDocument>.Filter.Eq("skillId", skill["_id"])),
        Builders<BsonDocument>.Update.PullFilter<BsonDocument>("skills", Builders<BsonDocument>.Filter.Eq("skillId", skill["_id"])));
      await skills.DeleteOneAsync(Builders<BsonDocument>.Filter.Eq("_id", skill["_id"]));
      Console.WriteLine(pulled.ModifiedCount == 0
        ? $"  [OK] skill '{skill["name"].AsString}' removida."
        : $"  [OK] skill '{skill["name"].AsString}' removida; atribuicao retirada de {pulled.ModifiedCount} agente(s).");
    }

    var templates = db.GetCollection<BsonDocument>("prompt_templates");
    var removedFilter = Builders<BsonDocument>.Filter.Or(
      RemovedTemplatePrefixes
        .Select(prefix => Builders<BsonDocument>.Filter.Regex("name", new BsonRegularExpression("^" + System.Text.RegularExpressions.Regex.Escape(prefix))))
        .Append(Builders<BsonDocument>.Filter.Eq("name", DivergenceTemplate)));
    var removed = await templates.DeleteManyAsync(removedFilter);
    Console.WriteLine($"  [OK] {removed.DeletedCount} template(s) de hook do registro manual de step removido(s).");

    foreach (var (name, resource) in UpdatedTemplates)
    {
      var updated = await templates.UpdateOneAsync(
        Builders<BsonDocument>.Filter.Eq("name", name),
        Builders<BsonDocument>.Update.Set("content", SeedResources.ReadResourceText(resource)).Set("updatedAt", now));
      Console.WriteLine(updated.MatchedCount == 0 ? $"  [SKIP] template '{name}' ausente." : $"  [OK] template '{name}' atualizado.");
    }

    var bootstrap = db.GetCollection<BsonDocument>("bootstrap_documents");
    foreach (var (fileName, resource) in new[] { ("AGENTS.md", "AGENTS.template.md"), ("PROJECT.md", "PROJECT.template.md") })
    {
      var result = await bootstrap.UpdateOneAsync(
        Builders<BsonDocument>.Filter.And(
          Builders<BsonDocument>.Filter.Eq("projectId", BsonNull.Value),
          Builders<BsonDocument>.Filter.Eq("fileName", fileName)),
        Builders<BsonDocument>.Update.Set("template", SeedResources.ReadText(resource)).Set("updatedAt", now));
      Console.WriteLine(result.MatchedCount == 0
        ? $"  [SKIP] modelo compartilhado do {fileName} ausente."
        : $"  [OK] modelo compartilhado do {fileName} atualizado.");
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] skills e templates removidos nao sao recriados: workflow executa so pelo MAF.");
    return Task.CompletedTask;
  }
}
