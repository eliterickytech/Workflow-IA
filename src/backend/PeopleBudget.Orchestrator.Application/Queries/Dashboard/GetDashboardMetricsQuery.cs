using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Application.Configuration;

namespace PeopleBudget.Orchestrator.Application.Queries.Dashboard;

/// <summary>
/// Metricas do Painel Workflow (KPIs, graficos e visao executiva) no periodo informado.
///
/// <para>Escopo: o PROJETO ATIVO da sessao, para qualquer perfil. Nao ha corte por squad nem
/// pelo dono da execucao — o painel fala do projeto inteiro. <paramref name="ProjectId"/> e o
/// projeto ativo; o handler o valida contra os projetos acessiveis (fora deles nada aparece).
/// Sem projeto ativo na sessao vale o escopo padrao de projetos acessiveis.</para>
/// </summary>
public record GetDashboardMetricsQuery(
  DateTime? From = null,
  DateTime? To = null,
  Guid? ProjectId = null) : IRequest<DashboardMetricsDto>;

public class GetDashboardMetricsQueryHandler
  : IRequestHandler<GetDashboardMetricsQuery, DashboardMetricsDto>
{
  private const int TopN = 5;
  private readonly IWorkflowExecutionRepository _repository;
  private readonly IUserRepository _userRepository;
  private readonly ISquadRepository _squadRepository;
  private readonly IProjectSettingsRepository _projectSettingsRepository;
  private readonly ICurrentUserService _currentUser;
  private readonly Configuration.RoiOptions _roiFallback;

  public GetDashboardMetricsQueryHandler(
    IWorkflowExecutionRepository repository,
    IUserRepository userRepository,
    ISquadRepository squadRepository,
    IProjectSettingsRepository projectSettingsRepository,
    ICurrentUserService currentUser,
    Microsoft.Extensions.Options.IOptions<Configuration.RoiOptions> roiOptions)
  {
    _repository = repository;
    _userRepository = userRepository;
    _squadRepository = squadRepository;
    _projectSettingsRepository = projectSettingsRepository;
    _currentUser = currentUser;
    _roiFallback = roiOptions.Value;
  }

  public async Task<DashboardMetricsDto> Handle(GetDashboardMetricsQuery query, CancellationToken ct)
  {
    var now = DateTime.UtcNow;
    var from = (query.From ?? new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc)).ToUniversalTime();
    var to = (query.To ?? now).ToUniversalTime();

    var scope = await _currentUser.GetProjectScopeAsync(query.ProjectId ?? _currentUser.ActiveProjectId, ct);
    var allowedProjects = scope.AllProjects ? null : scope.ProjectIds;

    var executions = await _repository.GetForMetricsAsync(
      from, to, allowedProjectIds: allowedProjects, ct: ct);

    var prevFrom = from.AddMonths(-1);
    var prevTo = to.AddMonths(-1);
    var prevExecutions = await _repository.GetForMetricsAsync(
      prevFrom, prevTo, allowedProjectIds: allowedProjects, ct: ct);
    var prevMonthCost = Math.Round(prevExecutions.Sum(e => e.TotalCostUsd), 2);

    var kpis = BuildKpis(executions, prevMonthCost);
    var completedExecsForWorkflow = executions
      .Where(e => e.Status == EExecutionStatus.Completed)
      .ToList();
    var byWorkflow = completedExecsForWorkflow
      .GroupBy(WorkflowLabel)
      .Select(g => new WorkflowCountDto(g.Key, g.Count()))
      .OrderByDescending(x => x.Count)
      .ToList();

    var costByWorkflow = completedExecsForWorkflow
      .GroupBy(WorkflowLabel)
      .Select(g => new WorkflowCostDto(g.Key, Math.Round(g.Sum(e => e.TotalCostUsd), 2)))
      .OrderByDescending(x => x.Value)
      .ToList();

    var stepRuns = executions
      .SelectMany(e => e.StepRuns.Select(r => (Workflow: WorkflowLabel(e), ExecutionId: e.Id, Run: r)))
      .ToList();

    var topCostAgents = stepRuns
      .GroupBy(x => x.Run.AgentName)
      .Select(g => new AgentMetricDto(g.Key, g.Key, Math.Round(g.Sum(x => x.Run.CostUsd), 2)))
      .OrderByDescending(x => x.Value)
      .Take(TopN)
      .ToList();

    var topSlowAgents = stepRuns
      .Where(x => x.Run.DurationSeconds.HasValue)
      .GroupBy(x => x.Run.AgentName)
      .Select(g => new AgentMetricDto(g.Key, g.Key,
        Math.Round((decimal)g.Average(x => x.Run.DurationSeconds!.Value), 0)))
      .OrderByDescending(x => x.Value)
      .Take(TopN)
      .ToList();

    var avgCostAgents = stepRuns
      .GroupBy(x => x.Run.AgentName)
      .Select(g => new AgentMetricDto(g.Key, g.Key, Math.Round(g.Average(x => x.Run.CostUsd), 4)))
      .OrderByDescending(x => x.Value)
      .Take(TopN)
      .ToList();

    var activityTimeline = BuildTimeline(executions);
    var timePerWorkflow = BuildTimePerWorkflow(executions);
    var roiSettings = query.ProjectId.HasValue
      ? (await _projectSettingsRepository.GetByProjectAsync(query.ProjectId.Value, ct))?.Roi
      : null;
    var executive = await BuildExecutiveAsync(executions, kpis, roiSettings, ct);

    return new DashboardMetricsDto(
      from, to, kpis, byWorkflow, costByWorkflow,
      topCostAgents, topSlowAgents, avgCostAgents,
      activityTimeline, timePerWorkflow, executive);
  }

  private static string WorkflowLabel(WorkflowExecution e)
    => !string.IsNullOrWhiteSpace(e.WorkflowName) ? e.WorkflowName!
       : !string.IsNullOrWhiteSpace(e.Context) ? e.Context
       : "unknown";

  private static DashboardKpisDto BuildKpis(IReadOnlyList<WorkflowExecution> executions, decimal prevMonthCostUsd = 0)
  {
    var running = executions.Where(e => e.Status == EExecutionStatus.Running).ToList();
    var completed = executions.Count(e => e.Status == EExecutionStatus.Completed);
    var failed = executions.Count(e => e.Status == EExecutionStatus.Failed);
    var cancelled = executions.Count(e => e.Status == EExecutionStatus.Cancelled);

    var costMonth = Math.Round(executions.Sum(e => e.TotalCostUsd), 2);
    var tokensMonth = executions.Sum(e => (long)e.TotalTokens);

    var completedDurations = executions
      .Where(e => e.Status == EExecutionStatus.Completed && e.CompletedAt.HasValue)
      .Select(e => (e.CompletedAt!.Value - e.StartedAt).TotalSeconds)
      .Where(s => s > 0)
      .ToList();
    var avgTime = completedDurations.Count > 0 ? (int)completedDurations.Average() : 0;

    var progresses = running
      .Where(e => e.StepRuns.Count > 0)
      .Select(e => 100.0 * e.StepRuns.Count(r => r.EndedAt != null) / e.StepRuns.Count)
      .ToList();
    var avgProgress = progresses.Count > 0 ? (int)Math.Round(progresses.Average()) : 0;

    return new DashboardKpisDto(
      running.Count, avgProgress, costMonth, prevMonthCostUsd, tokensMonth, avgTime,
      completed, failed, cancelled);
  }

  private static List<TimelinePointDto> BuildTimeline(IReadOnlyList<WorkflowExecution> executions)
    => executions
      .GroupBy(e => e.StartedAt.Date)
      .Select(g => new TimelinePointDto(g.Key, g.Count(), Math.Round(g.Sum(e => e.TotalCostUsd), 2)))
      .OrderBy(x => x.Day)
      .ToList();

  private static List<WorkflowTimeDto> BuildTimePerWorkflow(IReadOnlyList<WorkflowExecution> executions)
    => executions
      .Where(e => e.Status == EExecutionStatus.Completed && e.CompletedAt.HasValue)
      .GroupBy(WorkflowLabel)
      .Select(g =>
      {
        var durations = g.Select(e => (e.CompletedAt!.Value - e.StartedAt).TotalSeconds).Where(s => s > 0).ToList();
        if (durations.Count == 0) return new WorkflowTimeDto(g.Key, 0, 0);
        var avg = durations.Average();
        var std = durations.Count > 1
          ? Math.Sqrt(durations.Sum(d => (d - avg) * (d - avg)) / durations.Count)
          : 0;
        return new WorkflowTimeDto(g.Key, (int)avg, (int)std);
      })
      .OrderByDescending(x => x.AvgSeconds)
      .ToList();

  private async Task<DashboardExecutiveDto> BuildExecutiveAsync(
    IReadOnlyList<WorkflowExecution> executions,
    DashboardKpisDto kpis,
    RoiSettings? roiSettings,
    CancellationToken ct)
  {
    var throughput = kpis.Completed;
    var costPerIssue = throughput > 0 ? Math.Round(kpis.CostMonth / throughput, 2) : 0;

    var completedDurations = executions
      .Where(e => e.Status == EExecutionStatus.Completed && e.CompletedAt.HasValue)
      .Select(e => (e.CompletedAt!.Value - e.StartedAt).TotalHours)
      .Where(h => h > 0)
      .ToList();
    var leadTime = completedDurations.Count > 0 ? Math.Round(completedDurations.Average(), 1) : 0;

    var hourlyRate = roiSettings?.HourlyRateUsd ?? _roiFallback.HourlyRateUsd;
    var manualHours = roiSettings?.ManualHoursPerWorkflow != null && roiSettings.ManualHoursPerWorkflow.Count > 0
      ? new Dictionary<string, decimal>(roiSettings.ManualHoursPerWorkflow, StringComparer.OrdinalIgnoreCase)
      : new Dictionary<string, decimal>(_roiFallback.ManualHoursPerWorkflow, StringComparer.OrdinalIgnoreCase);

    var completedExecs = executions
      .Where(e => e.Status == EExecutionStatus.Completed)
      .ToList();
    var hoursEstimated = completedExecs
      .Where(e => e.WorkflowName != null)
      .Sum(e => manualHours.TryGetValue(e.WorkflowName!, out var h) ? h : 0m);

    var hoursAiSpent = (decimal)completedExecs
      .Where(e => e.CompletedAt.HasValue)
      .Sum(e => Math.Max(0, (e.CompletedAt!.Value - e.StartedAt).TotalHours));
    hoursAiSpent = Math.Round(hoursAiSpent, 2);

    var hoursSaved = Math.Round(hoursEstimated - hoursAiSpent, 2);
    var humanCost = Math.Round(hoursEstimated * hourlyRate, 2);
    var aiCost = kpis.CostMonth;
    var humanSupervisionCost = Math.Round(hoursAiSpent * hourlyRate, 2);
    var totalAiCost = Math.Round(aiCost + humanSupervisionCost, 2);
    var netRoi = Math.Round(humanCost - totalAiCost, 2);
    var roi = totalAiCost > 0
      ? Math.Round((humanCost - totalAiCost) / totalAiCost * 100, 1)
      : (humanCost > 0 ? 100m : 0m);

    var adoption = await BuildAdoptionAsync(executions, ct);

    return new DashboardExecutiveDto(
      Roi: roi,
      Throughput: throughput,
      LeadTimeHours: leadTime,
      CostPerIssue: costPerIssue,
      Adoption: adoption,
      RoiBreakdown: new RoiBreakdownDto(
        HoursEstimated:          hoursEstimated,
        HoursAiSpent:            hoursAiSpent,
        HoursSaved:              hoursSaved,
        HourCostUsd:             hourlyRate,
        HumanCostUsd:            humanCost,
        AiCostUsd:               aiCost,
        HumanSupervisionCostUsd: humanSupervisionCost,
        TotalAiCostUsd:          totalAiCost,
        NetRoiUsd:               netRoi));
  }

  /// <summary>Constroi a lista de adocao por squad agrupando execucoes
  /// Completed do periodo pelo OwnerUserId -> UserSquad.Area -> Squad.Name.
  /// E uma VISAO (distribuicao do projeto entre as squads), nao um filtro: as execucoes
  /// ja chegam recortadas pelo projeto ativo.</summary>
  private async Task<List<SquadAdoptionDto>> BuildAdoptionAsync(
    IReadOnlyList<WorkflowExecution> executions,
    CancellationToken ct)
  {
    var completed = executions
      .Where(e => e.Status == EExecutionStatus.Completed && !string.IsNullOrEmpty(e.OwnerUserId))
      .ToList();
    if (completed.Count == 0) return new List<SquadAdoptionDto>();

    var userIds = completed.Select(e => e.OwnerUserId!).Distinct().ToList();

    var squads = await _squadRepository.ListAsync(isActive: true, ct);
    var areaName = squads.ToDictionary(s => s.Slug, s => s.Name, StringComparer.OrdinalIgnoreCase);
    var slugById = squads.ToDictionary(s => s.Id.Value, s => s.Slug);

    var userArea = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    foreach (var uid in userIds)
    {
      if (!Guid.TryParse(uid, out var guid)) continue;
      var u = await _userRepository.GetByIdAsync(new UserId(guid), ct);
      var firstSquad = u?.Projects.FirstOrDefault()?.SquadIds.FirstOrDefault();
      if (firstSquad != null && slugById.TryGetValue(firstSquad.Value, out var slug)) userArea[uid] = slug;
    }
    if (userArea.Count == 0) return new List<SquadAdoptionDto>();

    var grouped = completed
      .Where(e => userArea.ContainsKey(e.OwnerUserId!))
      .GroupBy(e => userArea[e.OwnerUserId!])
      .Select(g => (Area: g.Key, Count: g.Count()))
      .ToList();
    var total = grouped.Sum(g => g.Count);
    if (total == 0) return new List<SquadAdoptionDto>();

    return grouped
      .OrderByDescending(g => g.Count)
      .Select(g => new SquadAdoptionDto(
        areaName.GetValueOrDefault(g.Area) ?? g.Area,
        g.Count,
        (int)Math.Round(100.0 * g.Count / total)))
      .ToList();
  }
}
