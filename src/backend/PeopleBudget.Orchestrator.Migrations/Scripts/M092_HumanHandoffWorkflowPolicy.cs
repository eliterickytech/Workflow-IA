using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>Ativa a politica ja implementada sem recriar execucoes, decidir gates ou tocar em agentes ativos.</summary>
public sealed class M092_HumanHandoffWorkflowPolicy : IMigration
{
  public string Version => "1.91.0";
  public string Name => "Aprovacao humana avanca entre agentes; ajuste retorna sem nova execucao";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var filter = new BsonDocument
    {
      { "steps.0", new BsonDocument("$exists", true) },
      { "catalogKey", new BsonDocument("$ne", "harness") },
      { "humanHandoffsRequired", new BsonDocument("$ne", true) }
    };
    var result = await context.Database.GetCollection<BsonDocument>("workflows").UpdateManyAsync(filter,
      Builders<BsonDocument>.Update.Set("humanHandoffsRequired", true).Set("updatedAt", DateTime.UtcNow));
    Console.WriteLine($"  [OK] {result.ModifiedCount} workflow(s) com passagem humana entre agentes; execucoes e gates preservados.");
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Preservar a decisao humana e o historico de handoffs.");
}
