using PeopleBudget.Orchestrator.Domain.Aggregates.SpecRefinement;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>Reutiliza a certeza persistida do Refinamento, sem criar outra metrica.</summary>
public sealed class SddRefinementContext(ISpecRefinementRepository refinements)
{
  public const int MinimumCertainty = 80;

  public async Task<SpecRefinement?> LoadAsync(Guid? projectId, string issueKey, CancellationToken ct)
  {
    if (projectId is not Guid project || string.IsNullOrWhiteSpace(issueKey)) return null;
    var technical = await refinements.GetByProjectIssueAsync(project, issueKey, ESpecRefinementMode.Technical, ct);
    var business = await refinements.GetByProjectIssueAsync(project, issueKey, ESpecRefinementMode.Business, ct);
    return new[] { technical, business }.Where(s => s is { IsActive: true, Certainty: >= 0 and <= 100 }
        && s.ProjectId == project && s.IssueKey == issueKey
        && (!string.IsNullOrWhiteSpace(s.Artifact) || s.Documents?.AsMap().Count > 0))
      .OrderByDescending(s => s!.UpdatedAt).FirstOrDefault();
  }
}
