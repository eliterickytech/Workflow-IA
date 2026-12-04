using MediatR;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.DevOps;

/// <summary>
/// Contexto para abertura de PR de um subprojeto (RIC-160), resolvido do BANCO — substitui
/// o que a skill git-pr-open lia de projects.azureDevOps/prTemplates no config.json.
/// </summary>
public sealed record PrContextDto(
  string RepoName,
  string? TargetBranch,
  string? AzureOrganization,
  string? AzureProject,
  string? PrTemplateName);

/// <summary>Resolve o <see cref="PrContextDto"/> de um subprojeto pelo id.</summary>
public sealed record GetPrContextQuery(Guid SubProjectId) : IRequest<PrContextDto?>;

public sealed class GetPrContextQueryHandler : IRequestHandler<GetPrContextQuery, PrContextDto?>
{
  private readonly ISubProjectRepository _subProjects;
  private readonly IProjectSettingsRepository _projectSettings;

  public GetPrContextQueryHandler(ISubProjectRepository subProjects, IProjectSettingsRepository projectSettings)
  {
    _subProjects = subProjects;
    _projectSettings = projectSettings;
  }

  public async Task<PrContextDto?> Handle(GetPrContextQuery query, CancellationToken ct)
  {
    var sub = await _subProjects.GetByIdAsync(new SubProjectId(query.SubProjectId), ct);
    if (sub is null)
      return null;

    var devOps = sub.ProjectId is { } projectId
      ? (await _projectSettings.GetByProjectAsync(projectId.Value, ct))?.DevOps
      : null;

    return new PrContextDto(
      sub.Name,
      devOps?.TargetBranch,
      devOps?.Organization,
      devOps?.Project,
      sub.PrTemplateName);
  }
}
