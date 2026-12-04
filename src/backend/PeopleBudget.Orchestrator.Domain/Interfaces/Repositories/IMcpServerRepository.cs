using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface IMcpServerRepository
{
  Task<McpServer?> GetByNameAsync(string name, CancellationToken ct = default);
  Task<McpServer?> GetByIdAsync(McpServerId id, CancellationToken ct = default);
  Task<IReadOnlyList<McpServer>> GetAllAsync(CancellationToken ct = default);
  /// <summary>Lista TODOS os servidores (inclui inativos) — para o admin.</summary>
  Task<IReadOnlyList<McpServer>> ListAllAsync(CancellationToken ct = default);
  Task AddAsync(McpServer server, CancellationToken ct = default);
  Task UpdateAsync(McpServer server, CancellationToken ct = default);
}
