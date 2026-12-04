using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Servidores de banco por ambiente (<c>mongodb-dev</c>, <c>mongodb-prod</c>) so servem as tools de
/// banco. A M041 procurava o servidor proprio pelo marcador nativo, que esses servidores tambem
/// levam, e cadastrou neles a <c>jira_download_attachments</c>: o gateway passou a anunciar
/// <c>mongodb-prod__jira_download_attachments</c>. Tira de cada servidor de ambiente toda tool que
/// nao e de banco. Idempotente.
/// </summary>
public class M042_ProductDatabaseServersOnlyDatabaseTools : IMigration
{
  public string Version => "1.41.0";
  public string Name => "Servidores de banco por ambiente ficam so com as tools de banco";

  /// <summary>Mesma lista de <c>ProductDatabaseTools.PerEnvironment</c> da Application.</summary>
  private static readonly string[] DatabaseTools =
  [
    "product_db_list_tenants", "product_db_list_collections", "product_db_find", "product_db_count",
    "product_db_aggregate", "product_db_explain", "product_db_indexes", "product_db_stats",
  ];

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var servers = context.Database.GetCollection<BsonDocument>("mcp_servers");
    var result = await servers.UpdateManyAsync(
      Builders<BsonDocument>.Filter.Exists("environment.PRODUCT_DB_ENVIRONMENT"),
      Builders<BsonDocument>.Update
        .PullFilter("tools", Builders<BsonDocument>.Filter.Nin("name", new BsonArray(DatabaseTools)))
        .Set("updatedAt", DateTime.UtcNow));
    Console.WriteLine($"  [OK] servidores de banco por ambiente revisados: {result.ModifiedCount} com tool que nao era de banco.");
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] sem volta: tool de outro conjunto nao pertence a servidor de banco.");
    return Task.CompletedTask;
  }
}
