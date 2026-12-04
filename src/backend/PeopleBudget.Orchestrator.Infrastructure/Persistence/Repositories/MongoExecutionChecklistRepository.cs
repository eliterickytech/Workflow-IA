using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

/// <summary>
/// <see cref="IExecutionChecklistRepository"/> sobre <c>execution_checklists</c>. O <c>_id</c> e o da
/// execucao, entao a busca e por chave primaria e nao precisa de indice extra. A troca filtra pela
/// versao lida: marcacoes concorrentes (agente e gate de entrega) nao se sobrescrevem.
/// </summary>
public sealed class MongoExecutionChecklistRepository : IExecutionChecklistRepository
{
  /// <summary>Nome da colecao.</summary>
  public const string CollectionName = "execution_checklists";

  private readonly IMongoCollection<ExecutionChecklist> _collection;

  public MongoExecutionChecklistRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<ExecutionChecklist>(CollectionName);
  }

  public async Task<ExecutionChecklist?> GetByExecutionAsync(Guid executionId, CancellationToken ct = default)
    => await _collection.Find(c => c.Id == executionId).FirstOrDefaultAsync(ct);

  public async Task<bool> TryAddAsync(ExecutionChecklist checklist, CancellationToken ct = default)
  {
    try
    {
      await _collection.InsertOneAsync(checklist, cancellationToken: ct);
      return true;
    }
    catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
    {
      return false;
    }
  }

  public async Task<bool> TryReplaceAsync(ExecutionChecklist checklist, int expectedVersion, CancellationToken ct = default)
  {
    var result = await _collection.ReplaceOneAsync(
      c => c.Id == checklist.Id && c.Version == expectedVersion, checklist, cancellationToken: ct);
    return result.ModifiedCount > 0 || result.MatchedCount > 0;
  }
}
