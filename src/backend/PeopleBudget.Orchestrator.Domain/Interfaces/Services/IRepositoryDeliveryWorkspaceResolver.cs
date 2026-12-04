using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Services;

public sealed record RepositoryRevisionInfo(ExecutionWorkspaceInfo Workspace, string Fingerprint);

/// <summary>Confere a branch da ISSUE, a origem do worktree e a revisao exata submetida aos gates.</summary>
public interface IRepositoryDeliveryWorkspaceResolver
{
  Task<RepositoryRevisionInfo> ResolveAsync(ExecutionWorkspaceInfo portalWorkspace, string? deliveredPath, CancellationToken ct);
}
