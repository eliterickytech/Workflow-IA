using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Modelo enxuto do AGENTS.md e textos dos hooks de sessao sem a pergunta de modo.
///
/// O modelo anterior carregava historico de decisoes, referencias a ISSUEs e uma tabela de
/// secoes por "modo de trabalho" que so faziam sentido quando o arquivo era unico para todos os
/// projetos. Com um documento por projeto e uma conta por projeto, nada disso tem leitor: so
/// consome tokens do prompt. O novo modelo traz cabecalho de versao, autor e data, os passos de
/// inicio da sessao (token do harness, subida do ambiente, versao do arquivo, ISSUE e workflow) e
/// os marcadores do catalogo.
///
/// Substitui o texto do modelo compartilhado e dos dois templates de hook pelo texto embutido.
/// Idempotente. Os documentos de projeto sao re-renderizados no proximo login ou sincronizacao,
/// porque o nucleo da renderizacao muda.
/// </summary>
public class M008_LeanBootstrapTemplate : IMigration
{
  public string Version => "1.7.0";
  public string Name => "Bootstrap: modelo enxuto do AGENTS.md e hooks de sessao sem pergunta de modo";

  private static readonly (string Name, string Resource)[] HookTemplates =
  [
    ("_shared/templates/hooks/session_context/context-session.md", "hook-template:session_context/context-session.md"),
    ("_shared/templates/hooks/workflow_trigger_gate/context-gate.md", "hook-template:workflow_trigger_gate/context-gate.md"),
  ];

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;

    var bootstrap = db.GetCollection<BsonDocument>("bootstrap_documents");
    var template = SeedResources.ReadText("AGENTS.template.md");
    var shared = Builders<BsonDocument>.Filter.And(
      Builders<BsonDocument>.Filter.Eq("projectId", BsonNull.Value),
      Builders<BsonDocument>.Filter.Eq("fileName", "AGENTS.md"));
    var result = await bootstrap.UpdateOneAsync(shared,
      Builders<BsonDocument>.Update.Set("template", template).Set("updatedAt", DateTime.UtcNow));
    Console.WriteLine(result.MatchedCount == 0
      ? "  [SKIP] modelo compartilhado do AGENTS.md ausente (rode a M005)."
      : $"  [OK] modelo compartilhado do AGENTS.md substituido ({template.Length} caracteres).");

    var templates = db.GetCollection<BsonDocument>("prompt_templates");
    foreach (var (name, resource) in HookTemplates)
    {
      var content = SeedResources.ReadResourceText(resource);
      var updated = await templates.UpdateOneAsync(
        Builders<BsonDocument>.Filter.Eq("name", name),
        Builders<BsonDocument>.Update.Set("content", content).Set("updatedAt", DateTime.UtcNow));
      Console.WriteLine(updated.MatchedCount == 0
        ? $"  [SKIP] template '{name}' ausente."
        : $"  [OK] template '{name}' atualizado.");
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] o texto anterior nao e restaurado; ele vive no historico do git.");
    return Task.CompletedTask;
  }
}
