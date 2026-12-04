using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Semeia em <c>prompt_templates</c> o template de hook que o codigo usa e o banco nao tinha.
///
/// O hook <c>execution_state_sync</c> carrega a mensagem <c>line-abandoned-expired</c> do disco,
/// e o disco e projecao do banco (familia <c>templates</c>, DbToFile). Sem o registro no banco o
/// arquivo versionado aparece como "novo no arquivo" com remocao pendente: um Prune o apagaria e
/// o hook passaria a responder "mensagem indisponivel". Idempotente: so insere quando ausente.
/// </summary>
public class M011_SeedMissingHookTemplate : IMigration
{
  public string Version => "1.10.0";
  public string Name => "Hooks: template line-abandoned-expired do execution_state_sync no banco";

  private const string TemplateName = "_shared/templates/hooks/execution_state_sync/line-abandoned-expired.md";
  private const string Resource = "hook-template:execution_state_sync/line-abandoned-expired.md";
  private static readonly Guid AdminUserId = new("22222222-2222-2222-2222-222222222222");

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var templates = context.Database.GetCollection<BsonDocument>("prompt_templates");
    var exists = await templates.Find(Builders<BsonDocument>.Filter.Eq("name", TemplateName)).AnyAsync();
    if (exists)
    {
      Console.WriteLine($"  [SKIP] '{TemplateName}' ja existe.");
      return;
    }

    var now = DateTime.UtcNow;
    await templates.InsertOneAsync(new BsonDocument
    {
      { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
      { "name", TemplateName },
      { "displayName", TemplateName },
      { "content", SeedResources.ReadResourceText(Resource) },
      { "version", "v1" },
      { "description", "Mensagem do hook execution_state_sync quando a execucao abandonada venceu o prazo." },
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

    Console.WriteLine($"  [OK] '{TemplateName}' inserido.");
  }

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var result = await context.Database.GetCollection<BsonDocument>("prompt_templates")
      .DeleteOneAsync(Builders<BsonDocument>.Filter.Eq("name", TemplateName));
    Console.WriteLine(result.DeletedCount == 1 ? $"  [OK] '{TemplateName}' removido." : "  [SKIP] nada a remover.");
  }
}
