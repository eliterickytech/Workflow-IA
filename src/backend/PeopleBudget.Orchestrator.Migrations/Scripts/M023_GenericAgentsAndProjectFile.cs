using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// AGENTS.md generico e o projeto em <c>.ai/&lt;slug&gt;/PROJECT.md</c>.
///
/// O AGENTS.md da raiz era renderizado com o catalogo do projeto (subprojetos, workflows, agentes,
/// servidores MCP e o slug nos caminhos). Como a raiz do hub e uma so e atende muitos projetos, o
/// arquivo ficava com a cara do ultimo projeto sincronizado e errado para os outros. O AGENTS.md
/// passa a tratar so do harness e da execucao pelo Portal, e o que e do projeto ganha um modelo
/// proprio, renderizado em <c>.ai/&lt;slug&gt;/PROJECT.md</c>.
///
/// Substitui o modelo compartilhado do AGENTS.md, cria (ou atualiza) o modelo compartilhado do
/// PROJECT.md, remove sobrescrita de projeto do AGENTS.md (que o tornaria especifico de novo) e
/// atualiza o template <c>context-session</c>, que passa a citar os dois arquivos. Idempotente. Os
/// documentos de projeto sao renderizados na proxima subida da API ou Sincronizacao do Ambiente.
/// </summary>
public class M023_GenericAgentsAndProjectFile : IMigration
{
  public string Version => "1.22.0";
  public string Name => "Bootstrap: AGENTS.md generico e o projeto em .ai/<slug>/PROJECT.md";

  private const string CollectionName = "bootstrap_documents";
  private const string AgentsFileName = "AGENTS.md";
  private const string ProjectFileName = "PROJECT.md";
  private const string SessionTemplateName = "_shared/templates/hooks/session_context/context-session.md";
  private const string SessionTemplateResource = "hook-template:session_context/context-session.md";

  private static readonly Guid ProjectTemplateId = new("55555555-5555-5555-5555-555555555556");
  private static readonly Guid AdminUserId = new("22222222-2222-2222-2222-222222222222");

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var documents = db.GetCollection<BsonDocument>(CollectionName);
    var now = DateTime.UtcNow;

    var agents = SeedResources.ReadText("AGENTS.template.md");
    var agentsResult = await documents.UpdateOneAsync(Shared(AgentsFileName),
      Builders<BsonDocument>.Update.Set("template", agents).Set("updatedAt", now));
    Console.WriteLine(agentsResult.MatchedCount == 0
      ? "  [SKIP] modelo compartilhado do AGENTS.md ausente (rode a M005)."
      : $"  [OK] modelo compartilhado do AGENTS.md substituido pelo generico ({agents.Length} caracteres).");

    var project = SeedResources.ReadText("PROJECT.template.md");
    if (await documents.Find(Shared(ProjectFileName)).AnyAsync())
    {
      await documents.UpdateOneAsync(Shared(ProjectFileName),
        Builders<BsonDocument>.Update.Set("template", project).Set("updatedAt", now));
      Console.WriteLine($"  [OK] modelo compartilhado do PROJECT.md atualizado ({project.Length} caracteres).");
    }
    else
    {
      await documents.InsertOneAsync(new BsonDocument
      {
        { "_id", new BsonBinaryData(ProjectTemplateId, GuidRepresentation.CSharpLegacy) },
        { "projectId", BsonNull.Value },
        { "fileName", ProjectFileName },
        { "template", project },
        { "renderedContent", string.Empty },
        { "contentHash", BsonNull.Value },
        { "version", new BsonDocument { { "major", 1 }, { "minor", 0 }, { "patch", 0 } } },
        { "isActive", true },
        { "createdAt", now },
        { "updatedAt", now },
        { "createdBy", new BsonBinaryData(AdminUserId, GuidRepresentation.CSharpLegacy) },
        { "updatedBy", BsonNull.Value }
      });
      Console.WriteLine($"  [OK] modelo compartilhado do PROJECT.md criado ({project.Length} caracteres).");
    }

    var overrides = await documents.UpdateManyAsync(
      Builders<BsonDocument>.Filter.And(
        Builders<BsonDocument>.Filter.Ne("projectId", BsonNull.Value),
        Builders<BsonDocument>.Filter.Eq("fileName", AgentsFileName),
        Builders<BsonDocument>.Filter.Ne("template", BsonNull.Value)),
      Builders<BsonDocument>.Update.Set("template", BsonNull.Value).Set("updatedAt", now));
    Console.WriteLine(overrides.ModifiedCount == 0
      ? "  [SKIP] nenhum projeto com sobrescrita do AGENTS.md."
      : $"  [OK] sobrescrita do AGENTS.md removida em {overrides.ModifiedCount} projeto(s).");

    var session = await db.GetCollection<BsonDocument>("prompt_templates").UpdateOneAsync(
      Builders<BsonDocument>.Filter.Eq("name", SessionTemplateName),
      Builders<BsonDocument>.Update
        .Set("content", SeedResources.ReadResourceText(SessionTemplateResource))
        .Set("updatedAt", now));
    Console.WriteLine(session.MatchedCount == 0
      ? $"  [SKIP] template '{SessionTemplateName}' ausente."
      : $"  [OK] template '{SessionTemplateName}' atualizado.");
  }

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var removed = await context.Database.GetCollection<BsonDocument>(CollectionName).DeleteOneAsync(
      Builders<BsonDocument>.Filter.Eq("_id", new BsonBinaryData(ProjectTemplateId, GuidRepresentation.CSharpLegacy)));
    Console.WriteLine(removed.DeletedCount == 1
      ? "  [OK] modelo compartilhado do PROJECT.md removido."
      : "  [SKIP] modelo compartilhado do PROJECT.md ausente.");
    Console.WriteLine("  [SKIP] o texto anterior do AGENTS.md nao e restaurado; ele vive no historico do git.");
  }

  private static FilterDefinition<BsonDocument> Shared(string fileName)
    => Builders<BsonDocument>.Filter.And(
      Builders<BsonDocument>.Filter.Eq("projectId", BsonNull.Value),
      Builders<BsonDocument>.Filter.Eq("fileName", fileName));
}
