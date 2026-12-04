using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>O implementador generico usa o destino da atividade, sem herdar Management.</summary>
public sealed class M095_ExplicitDeveloperRepositoryTarget : IMigration
{
  public string Version => "1.94.0";
  public string Name => "ExpertDeveloper: remover destino implicito Management";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    await context.Database.GetCollection<BsonDocument>("agents").UpdateManyAsync(
      new BsonDocument { { "name", "ExpertDeveloper" }, { "subProjectScope", "Management" } },
      Builders<BsonDocument>.Update.Set("subProjectScope", BsonNull.Value).Set("updatedAt", DateTime.UtcNow));
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Nao restaurar destino implicito de outro repositorio.");
}
