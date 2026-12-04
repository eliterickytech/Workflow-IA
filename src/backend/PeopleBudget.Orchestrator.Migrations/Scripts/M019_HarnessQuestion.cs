using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Pergunta "Deseja utilizar o harness?" como passo 0 do AGENTS.md e os dois textos que o hook
/// <c>session_context</c> injeta para ela.
///
/// A resposta vira estado por sessao (<c>ma-hooks harness on|off</c>) que o <c>ma-hooks</c> le a
/// cada evento: com "Nao" so os guardrails de protecao rodam, com "Sim" o comando sobe o ambiente
/// do orquestrador. O modelo do AGENTS.md ganha o passo 0, e os templates <c>context-harness</c>
/// (a pergunta, com o id da sessao nos comandos) e <c>context-harness-off</c> (o aviso de sessao
/// sem harness) entram em <c>prompt_templates</c>. O disco e projecao do banco (familia
/// <c>templates</c>, DbToFile): sem o registro, os arquivos versionados apareceriam como remocao
/// pendente e um Prune os apagaria.
///
/// Idempotente: substitui o texto do modelo compartilhado e insere ou atualiza cada template. Os
/// documentos de projeto sao re-renderizados quando a API sobe.
/// </summary>
public class M019_HarnessQuestion : IMigration
{
  public string Version => "1.18.0";
  public string Name => "Harness: pergunta de uso no passo 0 do AGENTS.md e templates do session_context";

  private static readonly Guid AdminUserId = new("22222222-2222-2222-2222-222222222222");

  private static readonly (string Name, string Resource, string Description)[] HookTemplates =
  [
    ("_shared/templates/hooks/session_context/context-harness.md",
      "hook-template:session_context/context-harness.md",
      "Pergunta do harness no inicio da sessao, com o id da sessao nos comandos harness on e harness off."),
    ("_shared/templates/hooks/session_context/context-harness-off.md",
      "hook-template:session_context/context-harness-off.md",
      "Aviso de sessao com o harness desligado, injetado no lugar do contexto do orquestrador."),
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
    foreach (var (name, resource, description) in HookTemplates)
    {
      var content = SeedResources.ReadResourceText(resource);
      var now = DateTime.UtcNow;
      var filter = Builders<BsonDocument>.Filter.Eq("name", name);

      if (await templates.Find(filter).AnyAsync())
      {
        await templates.UpdateOneAsync(filter,
          Builders<BsonDocument>.Update.Set("content", content).Set("updatedAt", now));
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

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var templates = context.Database.GetCollection<BsonDocument>("prompt_templates");
    foreach (var (name, _, _) in HookTemplates)
    {
      var removed = await templates.DeleteOneAsync(Builders<BsonDocument>.Filter.Eq("name", name));
      Console.WriteLine(removed.DeletedCount == 1 ? $"  [OK] '{name}' removido." : $"  [SKIP] '{name}' ausente.");
    }
    Console.WriteLine("  [SKIP] o texto anterior do AGENTS.md nao e restaurado; ele vive no historico do git.");
  }
}
