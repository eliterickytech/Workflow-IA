using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.SpecAssistant;

/// <summary>Refinamentos da equipe enriquecidos com o sprint da issue (uma busca em lote no
/// tracker) para o agrupador Sprint Atual / Sprint Passada da tela, e com o nome do autor
/// de cada sessao (RIC-235).</summary>
public record GetSpecSidebarQuery(string UserId, Guid? ProjectId)
  : IRequest<IReadOnlyList<SpecSidebarItemDto>>;

public sealed class GetSpecSidebarQueryHandler
  : IRequestHandler<GetSpecSidebarQuery, IReadOnlyList<SpecSidebarItemDto>>
{
  private const int SidebarLimit = 100;

  private readonly ISpecRefinementRepository _refinements;
  private readonly IJiraIssueReader _jira;
  private readonly IUserRepository _users;
  private readonly ICurrentUserService _currentUser;

  public GetSpecSidebarQueryHandler(
    ISpecRefinementRepository refinements,
    IJiraIssueReader jira,
    IUserRepository users,
    ICurrentUserService currentUser)
  {
    _refinements = refinements;
    _jira = jira;
    _users = users;
    _currentUser = currentUser;
  }

  public async Task<IReadOnlyList<SpecSidebarItemDto>> Handle(
    GetSpecSidebarQuery request, CancellationToken cancellationToken)
  {
    var userId = Guid.TryParse(request.UserId, out var g) ? g : Guid.Empty;
    var squadScope = await _currentUser.GetSquadViewScopeAsync(cancellationToken);

    var list = await _refinements.ListByUserAsync(
      userId, SidebarLimit, includeInactive: true, projectId: request.ProjectId,
      squadScope: squadScope, ct: cancellationToken);

    var keys = list
      .Where(x => !string.IsNullOrWhiteSpace(x.IssueKey))
      .Select(x => x.IssueKey!)
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .ToList();
    var sprints = await _jira.GetSprintsAsync(request.UserId, keys, cancellationToken);

    var authors = await ResolveAuthorNamesAsync(list.Select(s => s.CreatedBy), cancellationToken);

    return list.Select(s =>
    {
      var sp = s.IssueKey is not null && sprints.TryGetValue(s.IssueKey, out var v) ? v : null;
      return new SpecSidebarItemDto(
        s.Id, s.IssueKey, (int)s.Mode, (int)s.Status, s.Certainty, s.Ready,
        s.IsActive, s.UpdatedAt, sp?.SprintId, sp?.SprintName, sp?.SprintState,
        s.CreatedBy,
        authors.TryGetValue(s.CreatedBy, out var name) ? name : null);
    }).ToList();
  }

  /// <summary>Uma busca por autor DISTINTO, nao por item: a lista da equipe repete as
  /// mesmas poucas pessoas em dezenas de sessoes.</summary>
  private async Task<Dictionary<Guid, string?>> ResolveAuthorNamesAsync(
    IEnumerable<Guid> authorIds, CancellationToken ct)
  {
    var names = new Dictionary<Guid, string?>();
    foreach (var id in authorIds.Where(i => i != Guid.Empty).Distinct())
    {
      var user = await _users.GetByIdAsync(new UserId(id), ct);
      names[id] = user?.PrimaryDisplayName ?? user?.PrimaryEmail;
    }
    return names;
  }
}
