using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

/// <summary>Busca pelo _id. Escritas em ramos distintos nao substituem o agregado da execucao.</summary>
public sealed class MongoExecutionProgressStore(IMongoDatabase database) : IExecutionProgressStore
{
  private readonly IMongoCollection<ProgressDocument> _collection = database.GetCollection<ProgressDocument>("execution_progress");

  public async Task SaveAsync(ExecutionProgressSnapshot snapshot, CancellationToken ct)
  {
    var field = $"runs.{snapshot.RunId}.sequence";
    var filter = Builders<ProgressDocument>.Filter.Eq(d => d.Id, snapshot.ExecutionId)
      & (Builders<ProgressDocument>.Filter.Exists(field, false)
        | Builders<ProgressDocument>.Filter.Lt(field, snapshot.Sequence));
    try
    {
      await _collection.UpdateOneAsync(filter,
        Builders<ProgressDocument>.Update.Set(d => d.Runs[snapshot.RunId], snapshot),
        new UpdateOptions { IsUpsert = true }, ct);
    }
    catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey) { }
  }

  public async Task<IReadOnlyList<ExecutionProgressSnapshot>> GetAsync(Guid executionId, CancellationToken ct)
  {
    var document = await _collection.Find(d => d.Id == executionId.ToString("D")).FirstOrDefaultAsync(ct);
    return document?.Runs.Values.OrderBy(r => r.StartedAt).ToArray() ?? [];
  }

  public sealed class ProgressDocument
  {
    public string Id { get; set; } = "";
    public Dictionary<string, ExecutionProgressSnapshot> Runs { get; set; } = new();
  }
}
