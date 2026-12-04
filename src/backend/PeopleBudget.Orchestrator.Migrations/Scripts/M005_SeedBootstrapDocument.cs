using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// AGENTS.md por projeto (RIC-280): cria a colecao <c>bootstrap_documents</c>, o indice unico
/// (projeto, arquivo) e o MODELO COMPARTILHADO do <c>AGENTS.md</c> a partir do proprio
/// <c>AGENTS.md</c> da raiz do repositorio, embutido neste projeto por Link no csproj como
/// <c>Seed/AGENTS.template.md</c> — o texto com os marcadores <c>{{PROJECT}}</c>,
/// <c>{{WORKFLOWS}}</c>, <c>{{AGENTS}}</c>, <c>{{MCP_SERVERS}}</c> e <c>{{VERSION}}</c>. Uma
/// fonte so: o arquivo versionado e a carga inicial sao o mesmo texto.
///
/// O documento de cada projeto NAO e criado aqui: ele nasce na primeira renderizacao (login
/// do usuario ou Sincronizacao do Ambiente), porque depende do catalogo do projeto naquele
/// momento.
///
/// Idempotente e NAO destrutiva: o modelo so e inserido se ainda nao existir. Quem ja editou o
/// modelo pelo Portal nao o perde ao rodar as migrations de novo — o banco e a verdade, e o
/// arquivo embutido e so a carga inicial.
/// </summary>
public class M005_SeedBootstrapDocument : IMigration
{
  public string Version => "1.4.0";
  public string Name => "Bootstrap: modelo compartilhado do AGENTS.md por projeto";

  private const string CollectionName = "bootstrap_documents";
  private const string IndexName = "ux_bootstrap_documents_project_file";
  private const string TemplateResource = "AGENTS.template.md";
  private const string AgentsFileName = "AGENTS.md";

  private static readonly Guid SharedTemplateId = new("55555555-5555-5555-5555-555555555555");
  private static readonly Guid AdminUserId = new("22222222-2222-2222-2222-222222222222");

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;

    var existing = (await (await db.ListCollectionNamesAsync()).ToListAsync())
      .ToHashSet(StringComparer.Ordinal);
    if (!existing.Contains(CollectionName))
    {
      await db.CreateCollectionAsync(CollectionName);
      Console.WriteLine($"  [OK] colecao {CollectionName} criada.");
    }

    var collection = db.GetCollection<BsonDocument>(CollectionName);
    await collection.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(
      Builders<BsonDocument>.IndexKeys.Ascending("projectId").Ascending("fileName"),
      new CreateIndexOptions { Name = IndexName, Unique = true }));

    var filter = Builders<BsonDocument>.Filter.And(
      Builders<BsonDocument>.Filter.Eq("projectId", BsonNull.Value),
      Builders<BsonDocument>.Filter.Eq("fileName", AgentsFileName));
    if (await collection.Find(filter).AnyAsync())
    {
      Console.WriteLine($"  [SKIP] modelo compartilhado de {AgentsFileName} ja existe; texto do banco preservado.");
      return;
    }

    var template = SeedResources.ReadText(TemplateResource);
    var now = DateTime.UtcNow;
    var document = new BsonDocument
    {
      { "_id", new BsonBinaryData(SharedTemplateId, GuidRepresentation.CSharpLegacy) },
      { "projectId", BsonNull.Value },
      { "fileName", AgentsFileName },
      { "template", template },
      { "renderedContent", string.Empty },
      { "contentHash", BsonNull.Value },
      { "version", new BsonDocument { { "major", 1 }, { "minor", 0 }, { "patch", 0 } } },
      { "isActive", true },
      { "createdAt", now },
      { "updatedAt", now },
      { "createdBy", new BsonBinaryData(AdminUserId, GuidRepresentation.CSharpLegacy) },
      { "updatedBy", BsonNull.Value }
    };

    await collection.InsertOneAsync(document);
    Console.WriteLine($"  [OK] modelo compartilhado de {AgentsFileName} criado ({template.Length} caracteres).");
  }

  /// <summary>Remove so o modelo compartilhado da carga inicial. Documentos de projeto e indice
  /// ficam: apaga-los descartaria renderizacoes que o Portal ja anunciou aos usuarios.</summary>
  public async Task DownAsync(IMongoMigrationContext context)
  {
    await context.Database.GetCollection<BsonDocument>(CollectionName).DeleteOneAsync(
      Builders<BsonDocument>.Filter.Eq("_id", new BsonBinaryData(SharedTemplateId, GuidRepresentation.CSharpLegacy)));
  }
}
