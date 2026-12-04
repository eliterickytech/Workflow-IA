using MediatR;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.DevOps;

/// <summary>
/// Resolve o <see cref="PrContextDto"/> de um subprojeto pelo NOME do repo (RIC-160):
/// a skill git-pr-open conhece o repoKey (que casa com <c>SubProject.RepoPath</c>, ex.:
/// <c>hr-peoplebudget-management</c>), nao o Guid nem o nome amigavel (<c>Management</c>).
/// O <c>RepoName</c> devolvido e o proprio repoKey (nome do repositorio no Azure DevOps).
/// Null se nenhum subprojeto casar. DevOps vem de <c>ProjectSettings.DevOps</c>.
/// </summary>
public sealed record GetPrContextByRepoQuery(string RepoName) : IRequest<PrContextDto?>;

public sealed class GetPrContextByRepoQueryHandler : IRequestHandler<GetPrContextByRepoQuery, PrContextDto?>
{
  private readonly ISubProjectRepository _subProjects;
  private readonly IProjectSettingsRepository _projectSettings;

  public GetPrContextByRepoQueryHandler(
    ISubProjectRepository subProjects, IProjectSettingsRepository projectSettings)
  {
    _subProjects = subProjects;
    _projectSettings = projectSettings;
  }

  public async Task<PrContextDto?> Handle(GetPrContextByRepoQuery query, CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(query.RepoName))
      return null;

    var all = await _subProjects.GetAllAsync(ct);
    var sub = all.FirstOrDefault(s =>
      !string.IsNullOrWhiteSpace(s.RepoPath)
      && string.Equals(s.RepoPath, query.RepoName, StringComparison.OrdinalIgnoreCase));
    if (sub is null)
      return null;

    var devOps = sub.ProjectId is { } projectId
      ? (await _projectSettings.GetByProjectAsync(projectId.Value, ct))?.DevOps
      : null;

    return new PrContextDto(
      query.RepoName,
      devOps?.TargetBranch,
      devOps?.Organization,
      devOps?.Project,
      sub.PrTemplateName);
  }
}
