using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Desativa no catalogo <c>tools</c> as cinco tools do drawio antigo que o servidor oficial
/// (<c>@drawio/mcp</c>) nao tem: <c>create_diagram</c>, <c>open_diagram</c>, <c>import_csv</c>,
/// <c>import_mermaid</c> e <c>fetch_diagram</c>. A M045 as tirou do cadastro do servidor, mas o
/// catalogo seguia listando-as como "Sem servidor". Tambem sai a atribuicao delas aos agentes.
/// Idempotente.
/// </summary>
public class M050_DeactivateLegacyDrawioTools : IMigration
{
  public string Version => "1.49.0";
  public string Name => "Desativa as tools do drawio antigo que o servidor oficial nao tem";

  private static readonly string[] Legacy = ["create_diagram", "open_diagram", "import_csv", "import_mermaid", "fetch_diagram"];

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var tools = context.Database.GetCollection<BsonDocument>("tools");
    var filter = Builders<BsonDocument>.Filter.In("name", Legacy);

    var ids = (await tools.Find(filter).Project(Builders<BsonDocument>.Projection.Include("_id")).ToListAsync())
      .Select(d => d["_id"])
      .ToList();

    var result = await tools.UpdateManyAsync(
      Builders<BsonDocument>.Filter.And(filter, Builders<BsonDocument>.Filter.Ne("isActive", false)),
      Builders<BsonDocument>.Update.Set("isActive", false).Set("updatedAt", DateTime.UtcNow));
    Console.WriteLine($"  [OK] {result.ModifiedCount} tool(s) do drawio antigo desativada(s).");

    if (ids.Count > 0)
      await context.Database.GetCollection<BsonDocument>("agents").UpdateManyAsync(
        FilterDefinition<BsonDocument>.Empty,
        Builders<BsonDocument>.Update.PullFilter("tools", Builders<BsonDocument>.Filter.In("toolId", ids)));
  }

  public async Task DownAsync(IMongoMigrationContext context)
  {
    await context.Database.GetCollection<BsonDocument>("tools").UpdateManyAsync(
      Builders<BsonDocument>.Filter.In("name", Legacy),
      Builders<BsonDocument>.Update.Set("isActive", true));
    Console.WriteLine("  [OK] tools do drawio antigo reativadas.");
  }
}
