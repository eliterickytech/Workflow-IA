using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Tools do <c>drawio</c> alinhadas ao servidor oficial (<c>npx -y @drawio/mcp</c>, documentado em
/// drawio.com/docs/manual/generate/drawio-mcp-server). O cadastro trazia cinco tools que o pacote nao
/// tem mais (<c>create_diagram</c>, <c>open_diagram</c>, <c>import_csv</c>, <c>import_mermaid</c>,
/// <c>fetch_diagram</c>): o gateway as anunciava e a chamada falhava. Faltava a
/// <c>get_drawio_reference</c>, que da ao modelo a sintaxe de XML e Mermaid aceita pelo draw.io.
/// A ativacao pelo Portal so acrescenta tools descobertas e nunca remove as que sumiram, por isso a
/// limpeza vem aqui. Idempotente.
/// </summary>
public class M045_DrawioToolsFromOfficialServer : IMigration
{
  public string Version => "1.44.0";
  public string Name => "drawio: tools alinhadas ao servidor oficial @drawio/mcp";

  private static readonly string[] Stale = ["create_diagram", "open_diagram", "import_csv", "import_mermaid", "fetch_diagram"];

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var servers = context.Database.GetCollection<BsonDocument>("mcp_servers");
    var filter = Builders<BsonDocument>.Filter.Eq("name", "drawio");
    var server = await servers.Find(filter).FirstOrDefaultAsync();
    if (server is null)
    {
      Console.WriteLine("  [SKIP] servidor drawio nao cadastrado.");
      return;
    }

    await servers.UpdateOneAsync(filter, Builders<BsonDocument>.Update
      .PullFilter("tools", Builders<BsonDocument>.Filter.In("name", new BsonArray(Stale)))
      .Set("updatedAt", DateTime.UtcNow));

    var has = server.GetValue("tools", new BsonArray()).AsBsonArray.OfType<BsonDocument>()
      .Any(t => t.GetValue("name", BsonNull.Value) == "get_drawio_reference");
    if (!has)
    {
      await servers.UpdateOneAsync(filter, Builders<BsonDocument>.Update.Push("tools", new BsonDocument
      {
        { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
        { "mcpServerId", server["_id"] },
        { "name", "get_drawio_reference" },
        { "description", "Referencia de sintaxe do draw.io (XML ou Mermaid) para gerar diagramas validos" },
        { "isEnabled", true },
      }));
    }

    Console.WriteLine("  [OK] tools do drawio alinhadas ao servidor oficial.");
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] sem volta: as tools retiradas nao existem mais no servidor.");
    return Task.CompletedTask;
  }
}
