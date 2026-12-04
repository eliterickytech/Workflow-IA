using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.Dashboard;

/// <summary>
/// Grafico "Tempo de desenvolvimento" do Painel Workflow: as <paramref name="Limit"/>
/// execucoes mais recentes (por inicio), independente do status, com o tempo dos agentes e
/// o tempo dos hooks de cada uma.
///
/// <para>Escopo identico ao dos demais paineis: projeto ativo da sessao (nunca alem do
/// acessivel), recorte de equipe via <see cref="TeamActivityScope"/> e, para quem nao e
/// admin, so as execucoes do proprio usuario — o mesmo corte das metricas ao lado.</para>
/// </summary>
public record GetDevelopmentTimeQuery(
  Guid? ProjectId,
  string? OwnerUserId = null,
  int Limit = GetDevelopmentTimeQueryHandler.DefaultLimit) : IRequest<DevelopmentTimeDto>;

public class GetDevelopmentTimeQueryHandler
  : IRequestHandler<GetDevelopmentTimeQuery, DevelopmentTimeDto>
{
  public const int DefaultLimit = 10;
  private const int MaxLimit = 50;

  /// <summary>Folga da busca quando o corte de equipe roda em memoria: o banco devolve as
  /// mais recentes do projeto e o filtro por atividade descarta parte delas.</summary>
  private const int TeamFetchFactor = 10;

  private readonly IWorkflowExecutionRepository _executions;
  private readonly IHookEventRepository _hookEvents;
  private readonly IActivityRepository _activities;
  private readonly ICurrentUserService _currentUser;

  public GetDevelopmentTimeQueryHandler(
    IWorkflowExecutionRepository executions,
    IHookEventRepository hookEvents,
    IActivityRepository activities,
    ICurrentUserService currentUser)
  {
    _executions = executions;
    _hookEvents = hookEvents;
    _activities = activities;
    _currentUser = currentUser;
  }

  public async Task<DevelopmentTimeDto> Handle(GetDevelopmentTimeQuery query, CancellationToken ct)
  {
    var limit = Math.Clamp(query.Limit, 1, MaxLimit);

    var scope = await _currentUser.GetProjectScopeAsync(query.ProjectId, ct);
    if (scope.IsEmpty) return Empty();
    var allowedProjects = scope.AllProjects ? null : (IReadOnlyCollection<Guid>)scope.ProjectIds;

    var teamActivityIds = await TeamActivityScope.ResolveActivityIdsAsync(_currentUser, _activities, ct);
    if (teamActivityIds is { Count: 0 }) return Empty();
    var teamSet = teamActivityIds?.ToHashSet();

    var fetch = teamSet is null ? limit : limit * TeamFetchFactor;
    var (items, _) = await _executions.ListAsync(
      status: null,
      workflow: null,
      issue: null,
      from: null,
      to: null,
      page: 1,
      pageSize: fetch,
      ownerUserId: query.OwnerUserId,
      activityId: null,
      allowedProjectIds: allowedProjects,
      ct: ct);

    var recent = items
      .Where(e => teamSet is null || (e.ActivityId is Guid activityId && teamSet.Contains(activityId)))
      .OrderByDescending(e => e.StartedAt)
      .Take(limit)
      .ToList();
    if (recent.Count == 0) return Empty();

    var events = await _hookEvents.ListByExecutionsAsync(
      recent.Select(e => e.Id.ToString()).ToList(), ct);
    var eventsByExecution = events
      .Where(e => e.ExecutionId is not null)
      .GroupBy(e => e.ExecutionId!, StringComparer.OrdinalIgnoreCase)
      .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

    var now = DateTime.UtcNow;
    var result = recent
      .Select(e =>
      {
        var (key, title) = e.SplitIssue();
        var hooks = eventsByExecution.TryGetValue(e.Id.ToString(), out var list) ? list : new();
        return new DevelopmentTimeItemDto(
          ExecutionId:  e.Id.ToString(),
          Issue:        e.IssueLabel(),
          IssueKey:     key,
          IssueTitle:   title,
          WorkflowName: e.WorkflowName,
          Status:       e.Status.ToString(),
          StartedAt:    e.StartedAt,
          AgentMs:      ExecutionTimeCalculator.AgentElapsedMs(e, now),
          HookMs:       ExecutionTimeCalculator.HookElapsedMs(hooks),
          HookCount:    hooks.Count);
      })
      .ToList();

    return new DevelopmentTimeDto(result);
  }

  private static DevelopmentTimeDto Empty() => new(new List<DevelopmentTimeItemDto>());
}
