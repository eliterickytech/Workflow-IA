using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Indice <c>executions.activityId</c>: a lista de Atividades passou a somar tokens e custo de
/// todas as execucoes de cada atividade da pagina, por agregacao com <c>$match</c> em
/// <c>activityId</c>. Sem o indice, cada carga da lista varreria a colecao inteira. As consultas
/// que ja filtravam por atividade (execucao aberta da atividade, historico da atividade) tambem
/// passam a usa-lo. Idempotente: criar um indice que ja existe com a mesma definicao nao faz nada.
/// </summary>
public class M070_ExecutionsActivityIndex : IMigration
{
  /// <summary>Nome proprio: <c>ix_executions_activity</c> ja existe, sobre o campo legado
  /// <c>activity</c>, e reaproveitar o nome faz o createIndexes falhar.</summary>
  private const string IndexName = "ix_executions_activity_id";

  /// <inheritdoc />
  public string Version => "1.69.0";

  /// <inheritdoc />
  public string Name => "Execucoes: indice por atividade para o consumo somado na lista de Atividades";

  /// <inheritdoc />
  public async Task UpAsync(IMongoMigrationContext context)
  {
    var executions = context.Database.GetCollection<BsonDocument>("executions");
    await executions.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(
      Builders<BsonDocument>.IndexKeys.Ascending("activityId"),
      new CreateIndexOptions { Name = IndexName }));
    Console.WriteLine($"  [OK] indice {IndexName} criado em executions.");
  }

  /// <inheritdoc />
  public async Task DownAsync(IMongoMigrationContext context)
  {
    var executions = context.Database.GetCollection<BsonDocument>("executions");
    using var cursor = await executions.Indexes.ListAsync();
    var names = (await cursor.ToListAsync()).Select(i => i["name"].AsString);
    if (names.Contains(IndexName))
      await executions.Indexes.DropOneAsync(IndexName);
  }
}
