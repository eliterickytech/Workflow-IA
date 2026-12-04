using PeopleBudget.Orchestrator.Domain.Aggregates.Role;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface IRoleRepository
{
  Task<Role?> GetByIdAsync(RoleId id, CancellationToken ct = default);
  Task<Role?> GetByNameAsync(string name, CancellationToken ct = default);

  /// <summary>Role pelo <c>Code</c> (slug estavel, identidade do RBAC). Checagens de
  /// permissao usam SEMPRE este lookup — nunca <see cref="GetByNameAsync"/>, pois o
  /// Name e editavel na tela Funcoes (RIC-187).</summary>
  Task<Role?> GetByCodeAsync(string code, CancellationToken ct = default);
  Task<IReadOnlyList<Role>> ListAsync(bool? isActive = null, CancellationToken ct = default);
  Task AddAsync(Role role, CancellationToken ct = default);
  Task UpdateAsync(Role role, CancellationToken ct = default);
}
