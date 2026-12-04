using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

public sealed class M080_LocalExecutionQueueIndex : IMigration
{
  private const string IndexName = "ix_executions_local_worker_queue";
  public string Version => "1.79.0";
  public string Name => "Indice da fila local por maquina e identidade do processo";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    await context.Database.GetCollection<BsonDocument>("executions").Indexes.CreateOneAsync(
      new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys
        .Ascending("statusId").Ascending("driver").Ascending("targetMachineName")
        .Ascending("targetProcessUser").Ascending("claimedBy").Ascending("queuedAt"),
        new CreateIndexOptions { Name = IndexName }));
  }

  public Task DownAsync(IMongoMigrationContext context)
    => context.Database.GetCollection<BsonDocument>("executions").Indexes.DropOneAsync(IndexName);
}
