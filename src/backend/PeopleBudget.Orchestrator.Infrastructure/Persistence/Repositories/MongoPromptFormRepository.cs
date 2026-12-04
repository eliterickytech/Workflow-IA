using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.PromptForm;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoPromptFormRepository : IPromptFormRepository
{
  private readonly IMongoCollection<PromptForm> _collection;

  public MongoPromptFormRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<PromptForm>("prompt_forms");
  }

  public async Task<PromptForm?> GetByIdAsync(PromptFormId id, CancellationToken ct = default)
    => await _collection.Find(form => form.Id == id).FirstOrDefaultAsync(ct);

  public async Task<PromptForm?> GetByNameAsync(string name, CancellationToken ct = default)
    => await _collection.Find(form => form.Name == name.Trim() && form.IsActive).FirstOrDefaultAsync(ct);

  public async Task<IReadOnlyList<PromptForm>> ListActiveAsync(CancellationToken ct = default)
    => await _collection.Find(form => form.IsActive).SortBy(form => form.Name).ToListAsync(ct);

  public Task AddAsync(PromptForm form, CancellationToken ct = default)
    => _collection.InsertOneAsync(form, cancellationToken: ct);

  public Task UpdateAsync(PromptForm form, CancellationToken ct = default)
    => _collection.ReplaceOneAsync(
      item => item.Id == form.Id,
      form,
      new ReplaceOptions { IsUpsert = false },
      ct);
}
