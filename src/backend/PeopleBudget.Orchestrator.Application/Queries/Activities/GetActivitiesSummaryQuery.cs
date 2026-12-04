using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.Activities;

/// <summary>
/// KPIs da tela de atividades. Conta as situacoes sobre o conjunto inteiro que
/// casa com os filtros (mesma base do <see cref="ListActivitiesQuery"/>), sem
/// olhar a pagina corrente — os cards de status nao podem refletir so a amostra
/// carregada. O filtro de status NAO entra aqui de proposito: os proprios cards
/// sao o detalhamento por status.
/// </summary>
public record GetActivitiesSummaryQuery(
  string? Search = null,
  string? CreatedBy = null,
  string? ProjectId = null,
  string? SubProjectId = null) : IRequest<ActivitiesSummaryDto>;

public class GetActivitiesSummaryQueryHandler
  : IRequestHandler<GetActivitiesSummaryQuery, ActivitiesSummaryDto>
{
  private readonly IActivityRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public GetActivitiesSummaryQueryHandler(IActivityRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  /// <summary>Mesmos escopos da listagem (projeto + equipe, RIC-87/RIC-235) para os
  /// KPIs nao contarem o que a lista nao mostra. As duas queries precisam usar o MESMO
  /// metodo de escopo: card que conta um conjunto e lista que mostra outro e o tipo de
  /// divergencia que ninguem percebe ate a reuniao de status.</summary>
  public async Task<ActivitiesSummaryDto> Handle(GetActivitiesSummaryQuery query, CancellationToken ct)
  {
    var requested = Guid.TryParse(query.ProjectId, out var rp) ? rp : (Guid?)null;
    var scope = await _currentUser.GetProjectScopeAsync(requested, ct);
    var allowed = scope.AllProjects ? null : (IReadOnlyCollection<Guid>)scope.ProjectIds;
    var squadScope = await _currentUser.GetSquadViewScopeAsync(ct);
    var createdBy = squadScope is null ? query.CreatedBy : null;

    var counts = await _repository.GetStatusCountsAsync(
      query.Search,
      createdBy,
      null,
      query.SubProjectId,
      allowed,
      squadScope,
      ct);

    return new ActivitiesSummaryDto(
      counts.Total,
      counts.Pending,
      counts.Running,
      counts.Completed,
      counts.Failed,
      counts.Inactive);
  }
}
