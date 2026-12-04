using MediatR;
using PeopleBudget.Orchestrator.Application.Commands.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.CatalogSync;

/// <summary>Snapshot dos gates + rastro fisico da projecao de uma atividade num
/// subprojeto (ADR-001 secao 7); null se a atividade nao existe.</summary>
public sealed record GetActivityProjectionStatusQuery(Guid SubProjectId, string Issue)
  : IRequest<ActivityProjectionResult?>;

public sealed class GetActivityProjectionStatusQueryHandler
  : IRequestHandler<GetActivityProjectionStatusQuery, ActivityProjectionResult?>
{
  private readonly IActivityRepository _activities;

  public GetActivityProjectionStatusQueryHandler(IActivityRepository activities) => _activities = activities;

  public async Task<ActivityProjectionResult?> Handle(GetActivityProjectionStatusQuery query, CancellationToken ct)
  {
    var activity = await _activities.GetByCodeAsync(query.Issue, ct);
    return activity is null ? null : ActivityProjectionResult.From(activity, query.SubProjectId);
  }
}
