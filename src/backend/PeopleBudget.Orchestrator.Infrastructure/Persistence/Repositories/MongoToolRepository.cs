using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Tool;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoToolRepository : IToolRepository
{
  private readonly IMongoCollection<Tool> _collection;

  public MongoToolRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<Tool>("tools");
  }

  public async Task<IReadOnlyList<Tool>> ListActiveAsync(CancellationToken ct = default)
    => await _collection
      .Find(tool => tool.IsActive)
      .SortBy(tool => tool.Name)
      .ToListAsync(ct);

  public async Task<Tool?> GetByIdAsync(ToolId id, CancellationToken ct = default)
    => await _collection.Find(tool => tool.Id == id).FirstOrDefaultAsync(ct);

  public async Task<Tool?> GetByNameAsync(string name, CancellationToken ct = default)
    => await _collection.Find(tool => tool.Name == name.Trim() && tool.IsActive).FirstOrDefaultAsync(ct);

  public Task AddAsync(Tool tool, CancellationToken ct = default)
    => _collection.InsertOneAsync(tool, cancellationToken: ct);

  public Task UpdateAsync(Tool tool, CancellationToken ct = default)
    => _collection.ReplaceOneAsync(
      item => item.Id == tool.Id,
      tool,
      new ReplaceOptions { IsUpsert = false },
      ct);
}
