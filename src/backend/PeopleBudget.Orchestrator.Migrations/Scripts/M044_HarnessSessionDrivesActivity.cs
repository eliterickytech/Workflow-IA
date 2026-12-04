using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Sessao do harness conduz a atividade e "Nao" desliga tudo.
///
/// <para>"Nao" na primeira pergunta passou a ser sessao sem nada do harness: nenhum hook, nem os de
/// protecao, nenhuma chamada a API, nenhum MCP. Antes da resposta tambem nada chama a API. "Sim"
/// sobe tudo e a sessao (CLI ou chat do editor) assume a ISSUE sem escolher workflow: a atividade
/// e cadastrada com o workflow Harness, a sessao analisa a ISSUE e o operador decide cada passo. O
/// MAF com workflow do catalogo fica no Portal.</para>
///
/// <para>Regrava o modelo compartilhado do AGENTS.md (passos 0 e 3) e os textos dos hooks que dizem
/// isso ao modelo. Idempotente: atualiza ou insere cada template.</para>
/// </summary>
public class M044_HarnessSessionDrivesActivity : IMigration
{
  public string Version => "1.43.0";
  public string Name => "Harness: sessao conduz a atividade (workflow Harness) e o Nao desliga todos os hooks";

  private static readonly Guid AdminUserId = new("22222222-2222-2222-2222-222222222222");

  private static readonly (string Name, string Resource, string Description)[] HookTemplates =
  [
    ("_shared/templates/hooks/session_context/context-harness.md",
      "hook-template:session_context/context-harness.md",
      "Pergunta do harness no inicio da sessao, com o id da sessao nos comandos harness on e harness off."),
    ("_shared/templates/hooks/session_context/context-harness-off.md",
      "hook-template:session_context/context-harness-off.md",
      "Aviso de sessao com o harness desligado: nenhum hook, nenhuma API, nenhum MCP."),
    ("_shared/templates/hooks/workflow_trigger_gate/context-gate.md",
      "hook-template:workflow_trigger_gate/context-gate.md",
      "Inicio de atividade na sessao do harness: ISSUE, start-harness, analise e proximo passo pelo operador."),
    ("_shared/templates/hooks/workflow_trigger_gate/block-unregistered.md",
      "hook-template:workflow_trigger_gate/block-unregistered.md",
      "Bloqueio de escrita sem atividade assumida na sessao do harness."),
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
    foreach (var (name, resource, description) in HookTemplates)
    {
      var content = SeedResources.ReadResourceText(resource);
      var now = DateTime.UtcNow;
      var filter = Builders<BsonDocument>.Filter.Eq("name", name);

      if (await templates.Find(filter).AnyAsync())
      {
        await templates.UpdateOneAsync(filter,
          Builders<BsonDocument>.Update.Set("content", content).Set("description", description).Set("updatedAt", now));
        Console.WriteLine($"  [OK] template '{name}' atualizado.");
        continue;
      }

      await templates.InsertOneAsync(new BsonDocument
      {
        { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
        { "name", name },
        { "displayName", name },
        { "content", content },
        { "version", "v1" },
        { "description", description },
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
      Console.WriteLine($"  [OK] template '{name}' inserido.");
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] o texto anterior nao e restaurado; ele vive no historico do git.");
    return Task.CompletedTask;
  }
}
