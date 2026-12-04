using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Cli;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoCliSessionLogRepository : ICliSessionLogRepository
{
  private readonly IMongoCollection<CliSessionLog> _collection;

  public MongoCliSessionLogRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<CliSessionLog>("cli_session_logs");
  }

  public async Task<CliSessionLog?> GetBySessionIdAsync(string sessionId, CancellationToken ct = default)
    => await _collection.Find(log => log.SessionId == sessionId).FirstOrDefaultAsync(ct);

  public async Task<CliSessionLog?> GetLatestByActivityAsync(Guid activityId, CancellationToken ct = default)
    => await _collection
      .Find(log => log.ActivityId == activityId)
      .SortByDescending(log => log.StartedAt)
      .FirstOrDefaultAsync(ct);

  /// <summary>
  /// Upsert pela chave natural (SessionId) e nao pelo Id: o gravador acumula em memoria
  /// e regrava periodicamente a MESMA sessao, entao insercao pura duplicaria a trilha.
  /// </summary>
  public Task UpsertAsync(CliSessionLog log, CancellationToken ct = default)
    => _collection.ReplaceOneAsync(
      item => item.SessionId == log.SessionId,
      log,
      new ReplaceOptions { IsUpsert = true },
      ct);
}
