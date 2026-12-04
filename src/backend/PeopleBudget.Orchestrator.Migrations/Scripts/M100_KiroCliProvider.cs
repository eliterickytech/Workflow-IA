using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>Publica Kiro sem sobrescrever catalogo, concessoes ou credenciais existentes.</summary>
public sealed class M100_KiroCliProvider : IMigration
{
  public string Version => "1.99.0";
  public string Name => "Kiro CLI V3 para Worker local e remoto";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    await InsertAsync(context, "llm_providers", "name", "kiro");
    await InsertAsync(context, "prerequisites", "key", "cli-kiro");
  }

  private static async Task InsertAsync(IMongoMigrationContext context, string collectionName, string key, string value)
  {
    var seed = SeedResources.ReadArray(collectionName + ".json").OfType<BsonDocument>()
      .Single(document => document.GetValue(key, BsonNull.Value) == value);
    var changes = new BsonDocument("$setOnInsert", seed);
    await context.Database.GetCollection<BsonDocument>(collectionName)
      .UpdateOneAsync(new BsonDocument(key, value), changes, new UpdateOptions { IsUpsert = true });
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Preservar configuracao e historico do provedor Kiro; desabilitar no catalogo para novas execucoes.");
}
