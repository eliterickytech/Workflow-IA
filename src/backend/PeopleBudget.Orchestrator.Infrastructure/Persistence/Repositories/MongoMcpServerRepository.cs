using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoMcpServerRepository : IMcpServerRepository
{
  private readonly IMongoCollection<McpServer> _collection;

  public MongoMcpServerRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<McpServer>("mcp_servers");
  }

  public async Task<McpServer?> GetByNameAsync(string name, CancellationToken ct = default)
    => await _collection.Find(server => server.Name == name.Trim()).FirstOrDefaultAsync(ct);

  public async Task<McpServer?> GetByIdAsync(McpServerId id, CancellationToken ct = default)
    => await _collection.Find(server => server.Id == id).FirstOrDefaultAsync(ct);

  public async Task<IReadOnlyList<McpServer>> GetAllAsync(CancellationToken ct = default)
    => await _collection.Find(server => server.IsActive).ToListAsync(ct);

  public async Task<IReadOnlyList<McpServer>> ListAllAsync(CancellationToken ct = default)
    => await _collection.Find(FilterDefinition<McpServer>.Empty).SortBy(s => s.Name).ToListAsync(ct);

  public Task AddAsync(McpServer server, CancellationToken ct = default)
    => _collection.InsertOneAsync(server, cancellationToken: ct);

  public Task UpdateAsync(McpServer server, CancellationToken ct = default)
    => _collection.ReplaceOneAsync(
      item => item.Id == server.Id,
      server,
      new ReplaceOptions { IsUpsert = false },
      ct);
}
