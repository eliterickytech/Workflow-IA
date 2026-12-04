using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Bootstrap;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

/// <summary>Colecao <c>bootstrap_documents</c> (RIC-280). Indice unico (projectId, fileName)
/// garante um modelo compartilhado e um documento por projeto para cada arquivo.</summary>
public class MongoBootstrapDocumentRepository : IBootstrapDocumentRepository
{
  public const string CollectionName = "bootstrap_documents";

  private readonly IMongoCollection<BootstrapDocument> _collection;

  public MongoBootstrapDocumentRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<BootstrapDocument>(CollectionName);
  }

  public async Task<BootstrapDocument?> GetByIdAsync(BootstrapDocumentId id, CancellationToken ct = default)
    => await _collection.Find(d => d.Id == id).FirstOrDefaultAsync(ct);

  public async Task<BootstrapDocument?> GetSharedTemplateAsync(string fileName, CancellationToken ct = default)
  {
    var b = Builders<BootstrapDocument>.Filter;
    var filter = b.And(
      b.Eq(d => d.ProjectId, null),
      b.Eq(d => d.FileName, fileName),
      b.Eq(d => d.IsActive, true));
    return await _collection.Find(filter).FirstOrDefaultAsync(ct);
  }

  public async Task<BootstrapDocument?> GetByProjectAsync(Guid projectId, string fileName, CancellationToken ct = default)
  {
    var b = Builders<BootstrapDocument>.Filter;
    var filter = b.And(
      b.Eq(d => d.ProjectId, projectId),
      b.Eq(d => d.FileName, fileName),
      b.Eq(d => d.IsActive, true));
    return await _collection.Find(filter).FirstOrDefaultAsync(ct);
  }

  public async Task<IReadOnlyList<BootstrapDocument>> ListByProjectAsync(Guid projectId, CancellationToken ct = default)
  {
    var b = Builders<BootstrapDocument>.Filter;
    var filter = b.And(b.Eq(d => d.ProjectId, projectId), b.Eq(d => d.IsActive, true));
    return await _collection.Find(filter).SortBy(d => d.FileName).ToListAsync(ct);
  }

  public Task AddAsync(BootstrapDocument document, CancellationToken ct = default)
    => _collection.InsertOneAsync(document, cancellationToken: ct);

  public Task UpdateAsync(BootstrapDocument document, CancellationToken ct = default)
    => _collection.ReplaceOneAsync(
      d => d.Id == document.Id,
      document,
      new ReplaceOptions { IsUpsert = false },
      ct);
}
