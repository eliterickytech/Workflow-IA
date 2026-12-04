using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoAiProviderRepository : IAiProviderRepository
{
  private readonly IMongoCollection<AiProvider> _collection;

  public MongoAiProviderRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<AiProvider>("llm_providers");
  }

  public async Task<AiProvider?> GetByIdAsync(AiProviderId id, CancellationToken ct = default)
    => await _collection.Find(provider => provider.Id == id).FirstOrDefaultAsync(ct);

  public async Task<AiProvider?> GetDefaultAsync(CancellationToken ct = default)
  {
    var provider = await _collection
      .Find(item => item.IsDefault && item.IsActive)
      .FirstOrDefaultAsync(ct);

    return provider ?? await _collection
      .Find(item => item.IsActive)
      .FirstOrDefaultAsync(ct);
  }

  public async Task<IReadOnlyList<AiProvider>> ListActiveAsync(CancellationToken ct = default)
    => await _collection.Find(p => p.IsActive).ToListAsync(ct);

  public Task AddAsync(AiProvider provider, CancellationToken ct = default)
    => _collection.InsertOneAsync(provider, cancellationToken: ct);

  public Task UpdateAsync(AiProvider provider, CancellationToken ct = default)
    => _collection.ReplaceOneAsync(
      item => item.Id == provider.Id,
      provider,
      new ReplaceOptions { IsUpsert = false },
      ct);

  public async Task<decimal?> GetModelInputCostPer1MUsdAsync(string modelName, CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(modelName))
      return null;

    var target = modelName.Trim();
    var providers = await _collection
      .Find(FilterDefinition<AiProvider>.Empty)
      .ToListAsync(ct);

    return providers
      .SelectMany(p => p.Models)
      .FirstOrDefault(m => string.Equals(m.Name, target, StringComparison.OrdinalIgnoreCase))
      ?.InputCostPer1MUsd;
  }
}
