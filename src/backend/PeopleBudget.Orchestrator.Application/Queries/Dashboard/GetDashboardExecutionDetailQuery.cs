using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.Dashboard;

/// <summary>
/// Detalhe de uma execucao para o drawer "Visualizar" da grade "Atividades do periodo" do Painel.
///
/// <para>Devolve <c>null</c> (o controller responde 404) quando a execucao nao existe OU
/// esta fora do escopo de quem pede — sem distinguir os dois casos, para nao confirmar a
/// existencia de execucao de outro projeto. O escopo e o mesmo da grade que abre o drawer
/// (<c>GET /api/dashboard/executions</c>): o projeto ativo da sessao, para qualquer perfil,
/// sem corte pelo dono da execucao.</para>
/// </summary>
/// <param name="ProjectId">Projeto ativo da sessao.</param>
public record GetDashboardExecutionDetailQuery(
  Guid ExecutionId,
  Guid? ProjectId = null) : IRequest<DashboardExecutionDetailDto?>;

public class GetDashboardExecutionDetailQueryHandler
  : IRequestHandler<GetDashboardExecutionDetailQuery, DashboardExecutionDetailDto?>
{
  private readonly IWorkflowExecutionRepository _executions;
  private readonly IHookEventRepository _hookEvents;
  private readonly IUserRepository _users;
  private readonly ISquadRepository _squads;
  private readonly ICurrentUserService _currentUser;

  public GetDashboardExecutionDetailQueryHandler(
    IWorkflowExecutionRepository executions,
    IHookEventRepository hookEvents,
    IUserRepository users,
    ISquadRepository squads,
    ICurrentUserService currentUser)
  {
    _executions = executions;
    _hookEvents = hookEvents;
    _users = users;
    _squads = squads;
    _currentUser = currentUser;
  }

  public async Task<DashboardExecutionDetailDto?> Handle(GetDashboardExecutionDetailQuery query, CancellationToken ct)
  {
    var execution = await _executions.GetByIdAsync(query.ExecutionId, ct);
    if (execution is null) return null;

    var scope = await _currentUser.GetProjectScopeAsync(query.ProjectId ?? _currentUser.ActiveProjectId, ct);
    if (!scope.AllProjects && (execution.ProjectId is not Guid projectId || !scope.Allows(projectId)))
      return null;

    var events = await _hookEvents.ListByExecutionAsync(execution.Id.ToString(), ct);
    var hooks = events
      .GroupBy(e => e.HookName, StringComparer.OrdinalIgnoreCase)
      .Select(g => new ExecutionHookUsageDto(
        g.First().HookName,
        g.Count(),
        ExecutionTimeCalculator.HookElapsedMs(g)))
      .OrderByDescending(h => h.TotalMs)
      .ThenByDescending(h => h.Count)
      .ThenBy(h => h.HookName, StringComparer.OrdinalIgnoreCase)
      .ToList();

    var owners = await ExecutionOwnerLookup.ResolveAsync(new[] { execution }, _users, _squads, ct);
    var owner = owners.TryGetValue(execution.Id, out var info) ? info : null;
    var (key, title) = execution.SplitIssue();

    return new DashboardExecutionDetailDto(
      ExecutionId:    execution.Id.ToString(),
      ActivityId:     execution.ActivityId?.ToString(),
      Issue:          execution.IssueLabel(),
      IssueKey:       key,
      IssueTitle:     title,
      WorkflowName:   execution.WorkflowName,
      Status:         execution.Status.ToString(),
      StartedAt:      execution.StartedAt,
      CompletedAt:    execution.CompletedAt,
      UserId:         execution.OwnerUserId,
      UserName:       owner?.Name,
      Squad:          owner?.Squad,
      AgentMs:        ExecutionTimeCalculator.AgentElapsedMs(execution, DateTime.UtcNow),
      HookTotalMs:    hooks.Sum(h => h.TotalMs),
      HookTotalCount: hooks.Sum(h => h.Count),
      Hooks:          hooks,
      TotalTokens:    execution.TotalTokens,
      TotalCostUsd:   execution.TotalCostUsd,
      CostReported:   execution.TotalCostUsd > 0 || execution.StepRuns.Any(r => r.CostReported == true),
      StepCount:      execution.StepRuns.Count,
      TokensEstimatedSteps:   execution.StepRuns.Count(r => r.TokensEstimated),
      TokensNotMeasuredSteps: execution.StepRuns.Count(r => r.TokensNotMeasured));
  }
}
