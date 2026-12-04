using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Registro da ISSUE no Portal como PRIORIDADE ZERO da sessao do harness.
///
/// <para>O <c>start-harness</c> ja era o passo 3 do AGENTS.md, mas o modelo lia a ISSUE, o codigo e
/// ate respondia o pedido antes de registrar a atividade, e o trabalho ficava fora da contagem, do
/// tempo medido e dos tokens. O registro passa a ser a primeira acao depois de receber a ISSUE, com a
/// saida <c>[OK]</c> conferida e parada no <c>[ERRO]</c>.</para>
///
/// <para>Regrava o modelo compartilhado do AGENTS.md e os dois textos de hook que falam da ISSUE.
/// Idempotente: so atualiza o conteudo.</para>
/// </summary>
public sealed class M066_IssueRegistrationPriorityZero : IMigration
{
  public string Version => "1.65.0";
  public string Name => "Harness: registrar a ISSUE no Portal e a prioridade zero da sessao";

  private static readonly (string Name, string Resource)[] HookTemplates =
  [
    ("_shared/templates/hooks/session_context/context-harness.md",
      "hook-template:session_context/context-harness.md"),
    ("_shared/templates/hooks/workflow_trigger_gate/context-gate.md",
      "hook-template:workflow_trigger_gate/context-gate.md"),
  ];

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;

    var agents = SeedResources.ReadText("AGENTS.template.md");
    var shared = Builders<BsonDocument>.Filter.And(
      Builders<BsonDocument>.Filter.Eq("projectId", BsonNull.Value),
      Builders<BsonDocument>.Filter.Eq("fileName", "AGENTS.md"));
    var result = await db.GetCollection<BsonDocument>("bootstrap_documents").UpdateOneAsync(shared,
      Builders<BsonDocument>.Update.Set("template", agents).Set("updatedAt", DateTime.UtcNow));
    Console.WriteLine(result.MatchedCount == 0
      ? "  [SKIP] modelo compartilhado do AGENTS.md ausente (rode a M005)."
      : $"  [OK] modelo compartilhado do AGENTS.md substituido ({agents.Length} caracteres).");

    var templates = db.GetCollection<BsonDocument>("prompt_templates");
    foreach (var (name, resource) in HookTemplates)
    {
      var content = SeedResources.ReadResourceText(resource);
      var updated = await templates.UpdateOneAsync(Builders<BsonDocument>.Filter.Eq("name", name),
        Builders<BsonDocument>.Update.Set("content", content).Set("updatedAt", DateTime.UtcNow));
      Console.WriteLine(updated.MatchedCount > 0
        ? $"  [OK] template '{name}' atualizado."
        : $"  [SKIP] template '{name}' ausente (M044 cria).");
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] o texto anterior nao e restaurado; ele vive no historico do git.");
    return Task.CompletedTask;
  }
}
