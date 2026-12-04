using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.PromptTemplate;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoPromptTemplateRepository : IPromptTemplateRepository
{
  private readonly IMongoCollection<PromptTemplate> _collection;

  public MongoPromptTemplateRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<PromptTemplate>("prompt_templates");
  }

  public async Task<IReadOnlyList<PromptTemplate>> ListActiveAsync(CancellationToken ct = default)
    => await _collection
      .Find(template => template.IsActive)
      .SortBy(template => template.Name)
      .ToListAsync(ct);

  public async Task<PromptTemplate?> GetByIdAsync(PromptTemplateId id, CancellationToken ct = default)
    => await _collection.Find(template => template.Id == id).FirstOrDefaultAsync(ct);

  public async Task<PromptTemplate?> GetByNameAsync(string name, CancellationToken ct = default)
    => await _collection.Find(template => template.Name == name.Trim() && template.IsActive).FirstOrDefaultAsync(ct);

  public Task AddAsync(PromptTemplate template, CancellationToken ct = default)
    => _collection.InsertOneAsync(template, cancellationToken: ct);

  public Task UpdateAsync(PromptTemplate template, CancellationToken ct = default)
    => _collection.ReplaceOneAsync(
      item => item.Id == template.Id,
      template,
      new ReplaceOptions { IsUpsert = false },
      ct);
}
