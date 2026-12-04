using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public sealed class MongoCliDurableSessionStore(IMongoDatabase database) : ICliDurableSessionStore
{
  private readonly IMongoCollection<CliDurableSession> _collection = database.GetCollection<CliDurableSession>("cli_durable_sessions");
  public async Task<CliDurableSession?> GetAsync(Guid id, CancellationToken ct)
    => await _collection.Find(s => s.Id == id).FirstOrDefaultAsync(ct);

  public async Task<bool> SaveAsync(CliDurableSession session, long expectedRevision, CancellationToken ct)
  {
    if (expectedRevision == 0)
    {
      try { await _collection.InsertOneAsync(session, cancellationToken: ct); return true; }
      catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey) { return false; }
    }
    var result = await _collection.ReplaceOneAsync(s => s.Id == session.Id && s.Revision == expectedRevision, session, cancellationToken: ct);
    return result.ModifiedCount == 1;
  }
}
