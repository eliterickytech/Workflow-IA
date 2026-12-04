using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Access;

/// <summary>Fila de solicitacoes de acesso, isolada por area (CA-04). Admin Global
/// ve todas; admin da area ve apenas a AREA ATIVA (troca de area via switch-area
/// para ver outra); nao-admin nao ve fila.</summary>
public record ListAccessRequestsQuery(EAccessRequestStatus? Status)
  : IRequest<IReadOnlyList<AccessRequestDto>>;

public class ListAccessRequestsQueryHandler
  : IRequestHandler<ListAccessRequestsQuery, IReadOnlyList<AccessRequestDto>>
{
  private readonly ICurrentUserService _currentUser;
  private readonly IAccessRequestRepository _accessRequestRepository;
  private readonly IProjectRepository _projectRepository;

  public ListAccessRequestsQueryHandler(
    ICurrentUserService currentUser,
    IAccessRequestRepository accessRequestRepository,
    IProjectRepository projectRepository)
  {
    _currentUser = currentUser;
    _accessRequestRepository = accessRequestRepository;
    _projectRepository = projectRepository;
  }

  public async Task<IReadOnlyList<AccessRequestDto>> Handle(
    ListAccessRequestsQuery query, CancellationToken ct)
  {
    if (!_currentUser.IsAuthenticated) return Array.Empty<AccessRequestDto>();

    IReadOnlyCollection<ProjectId>? scope;
    if (_currentUser.IsGlobalAdmin)
    {
      scope = null;
    }
    else if (_currentUser.IsProjectAdmin && _currentUser.ActiveProjectId.HasValue)
    {
      scope = new[] { new ProjectId(_currentUser.ActiveProjectId.Value) };
    }
    else
    {
      return Array.Empty<AccessRequestDto>();
    }

    var items = await _accessRequestRepository.ListAsync(query.Status, scope, ct);
    if (items.Count == 0) return Array.Empty<AccessRequestDto>();

    var areaNameById = (await _projectRepository.GetAllAsync(ct))
      .ToDictionary(p => p.Id.Value, p => p.Name);

    return items
      .Select(r => r.ToDto(areaNameById.TryGetValue(r.AreaId.Value, out var name) ? name : null))
      .ToList();
  }
}
