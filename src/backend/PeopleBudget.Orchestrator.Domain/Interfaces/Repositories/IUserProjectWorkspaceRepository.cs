using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface IUserProjectWorkspaceRepository
{
  Task<UserProjectWorkspace?> GetByUserAndSubProjectIdAsync(
    UserId userId,
    SubProjectId subProjectId,
    CancellationToken ct = default);

  Task AddAsync(UserProjectWorkspace workspace, CancellationToken ct = default);
  Task UpdateAsync(UserProjectWorkspace workspace, CancellationToken ct = default);
}
