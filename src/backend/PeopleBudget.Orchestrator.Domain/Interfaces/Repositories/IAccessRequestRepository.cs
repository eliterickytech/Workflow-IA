using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AccessRequestAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.AccessRequest.AccessRequest;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface IAccessRequestRepository
{
  Task<AccessRequestAggregate?> GetByIdAsync(AccessRequestId id, CancellationToken ct = default);

  /// <summary>Solicitacao PENDENTE da mesma pessoa (por e-mail) para a mesma area —
  /// base da trava de duplicidade (CA-07).</summary>
  Task<AccessRequestAggregate?> GetPendingByEmailAndAreaAsync(
    string email, ProjectId areaId, CancellationToken ct = default);

  /// <summary>Lista solicitacoes filtradas por status (opcional) e por areas
  /// (opcional). `areaIds` null = todas as areas (admin global, RIC-87); caso
  /// contrario restringe as areas onde o chamador e admin (isolamento por area).</summary>
  Task<IReadOnlyList<AccessRequestAggregate>> ListAsync(
    EAccessRequestStatus? status,
    IReadOnlyCollection<ProjectId>? areaIds,
    CancellationToken ct = default);

  Task AddAsync(AccessRequestAggregate request, CancellationToken ct = default);
  Task UpdateAsync(AccessRequestAggregate request, CancellationToken ct = default);
}
