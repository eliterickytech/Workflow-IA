using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface IUserRepository
{
  Task<User?> GetByIdAsync(UserId id, CancellationToken ct = default);
  Task<User?> GetByEmailAsync(string email, CancellationToken ct = default);
  Task<User?> GetByGoogleIdAsync(string googleId, CancellationToken ct = default);

  /// <summary>Resolve a pessoa por um vinculo que carrega o hash do token de
  /// definicao de senha (fluxo de primeiro acesso). Null se nenhum bater.</summary>
  Task<User?> GetByPasswordSetupTokenHashAsync(string tokenHash, CancellationToken ct = default);

  Task AddAsync(User user, CancellationToken ct = default);
  Task UpdateAsync(User user, CancellationToken ct = default);
  Task DeleteAsync(UserId id, CancellationToken ct = default);

  /// <summary>Conta usuarios ATIVOS que possuem a funcao informada (roleIds contem o id).</summary>
  Task<int> CountActiveByRoleIdAsync(RoleId roleId, CancellationToken ct = default);

  /// <summary>
  /// Lista users com filtros opcionais + paginacao. `projectId` escopa ao projeto
  /// (users com um vinculo nesse projeto); `roleId` filtra por funcao.
  /// <paramref name="allowedProjectIds"/> aplica o escopo por projeto derivado no
  /// servidor (RIC-183, padrao RIC-87): <c>null</c> = sem restricao (Administrador
  /// Global); vazio = nada visivel; senao restringe a users com vinculo em algum
  /// dos projetos permitidos. Retorna (items, totalCount).
  /// </summary>
  Task<(IReadOnlyList<User> Items, int Total)> ListAsync(
    ProjectId? projectId,
    RoleId? roleId,
    bool? isActive,
    string? search,
    int page,
    int pageSize,
    IReadOnlyCollection<Guid>? allowedProjectIds = null,
    CancellationToken ct = default);
}
