using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Activity;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Dashboard;

/// <summary>
/// Painel Operacional do PROJETO ATIVO: atividades em andamento / em testes / concluidas,
/// distribuicao por workflow, concluidas por usuario e a serie semanal por usuario.
///
/// <para>Escopo: todas as atividades ativas do projeto ativo da sessao, para qualquer perfil
/// (admin ou nao), sem corte por squad nem por quem cadastrou. A unica excecao e o KPI
/// <c>UserCompleted</c> ("Concluidas · voce"), que continua so do usuario logado. O projeto
/// e validado contra os projetos acessiveis: fora deles o painel volta vazio.</para>
///
/// <para>"Em testes" mapeia para o status Aguardando aprovacao (nao ha status de teste
/// dedicado).</para>
/// </summary>
public record GetTeamDashboardQuery(
  Guid? UserId,
  Guid? ProjectId,
  DateTime? From = null,
  DateTime? To = null) : IRequest<TeamDashboardDto>;

public class GetTeamDashboardQueryHandler
  : IRequestHandler<GetTeamDashboardQuery, TeamDashboardDto>
{
  private const int TopUsers = 10;
  private const int TopWeeklyUsers = 8;

  private readonly IActivityRepository _activityRepository;
  private readonly IUserRepository _userRepository;
  private readonly IWorkflowRepository _workflowRepository;
  private readonly ICurrentUserService _currentUser;

  public GetTeamDashboardQueryHandler(
    IActivityRepository activityRepository,
    IUserRepository userRepository,
    IWorkflowRepository workflowRepository,
    ICurrentUserService currentUser)
  {
    _activityRepository = activityRepository;
    _userRepository = userRepository;
    _workflowRepository = workflowRepository;
    _currentUser = currentUser;
  }

  public async Task<TeamDashboardDto> Handle(GetTeamDashboardQuery query, CancellationToken ct)
  {
    var now = DateTime.UtcNow;
    var from = (query.From ?? new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc)).ToUniversalTime();
    var to = (query.To ?? now).ToUniversalTime();

    if (query.ProjectId is not Guid projectId || query.UserId is not Guid userId)
      return Empty(from, to);

    var scope = await _currentUser.GetProjectScopeAsync(projectId, ct);
    if (!scope.Allows(projectId))
      return Empty(from, to);

    var activities = (await _activityRepository.GetActiveByProjectAsync(projectId, ct)).ToList();

    bool CompletedInRange(Activity a) =>
      a.LastExecutionStatusId == ExecutionStatusCatalog.CompletedId
      && a.LastExecutionCompletedAt is DateTime c && c >= from && c <= to;

    var kpis = new TeamKpisDto(
      TeamRunning:   activities.Count(a => a.LastExecutionStatusId == ExecutionStatusCatalog.RunningId),
      TeamTesting:   activities.Count(a => a.LastExecutionStatusId == ExecutionStatusCatalog.AwaitingApprovalId),
      TeamCompleted: activities.Count(CompletedInRange),
      UserCompleted: activities.Count(a => a.CreatedBy == userId && CompletedInRange(a)));

    var byWorkflow = await BuildByWorkflowAsync(activities, ct);

    var completedInProject = activities.Where(CompletedInRange).ToList();
    var completedByUser = await BuildCompletedByUserAsync(completedInProject, ct);
    var weekly = await BuildWeeklyAsync(activities, now, ct);

    return new TeamDashboardDto(from, to, kpis, byWorkflow, completedByUser, weekly);
  }

  private async Task<List<WorkflowCountDto>> BuildByWorkflowAsync(List<Activity> activities, CancellationToken ct)
  {
    var grouped = activities
      .GroupBy(a => a.WorkflowId)
      .Select(g => (WorkflowId: g.Key, Count: g.Count()))
      .ToList();

    var names = new Dictionary<WorkflowId, string>();
    foreach (var wid in grouped.Select(g => g.WorkflowId).Distinct())
    {
      var wf = await _workflowRepository.GetByIdAsync(wid, ct);
      names[wid] = string.IsNullOrWhiteSpace(wf?.Name) ? "unknown" : wf!.Name;
    }

    return grouped
      .Select(g => new WorkflowCountDto(names[g.WorkflowId], g.Count))
      .OrderByDescending(x => x.Count)
      .ToList();
  }

  private async Task<List<UserCompletedCountDto>> BuildCompletedByUserAsync(List<Activity> completed, CancellationToken ct)
  {
    var grouped = completed
      .GroupBy(a => a.CreatedBy)
      .Select(g => (UserId: g.Key, Count: g.Count()))
      .OrderByDescending(x => x.Count)
      .Take(TopUsers)
      .ToList();

    var info = await ResolveUserInfoAsync(grouped.Select(g => g.UserId), ct);

    return grouped
      .Select(g => new UserCompletedCountDto(
        g.UserId.ToString(),
        g.Count,
        info.TryGetValue(g.UserId, out var i) ? i.DisplayName : null,
        info.TryGetValue(g.UserId, out var i2) ? i2.Email : null))
      .ToList();
  }

  private async Task<WeeklyByUserDto> BuildWeeklyAsync(List<Activity> activities, DateTime now, CancellationToken ct)
  {
    var today = now.Date;
    var mondayOffset = ((int)today.DayOfWeek + 6) % 7;
    var weekStart = DateTime.SpecifyKind(today.AddDays(-mondayOffset), DateTimeKind.Utc);
    var weekEnd = weekStart.AddDays(7);

    var inWeek = activities
      .Where(a => a.LastExecutionStatusId == ExecutionStatusCatalog.CompletedId
                  && a.LastExecutionCompletedAt is DateTime c && c >= weekStart && c < weekEnd)
      .ToList();

    var byUser = inWeek
      .GroupBy(a => a.CreatedBy)
      .Select(g =>
      {
        var counts = new int[7];
        foreach (var a in g)
        {
          var dayIdx = ((int)a.LastExecutionCompletedAt!.Value.DayOfWeek + 6) % 7;
          counts[dayIdx]++;
        }
        return (UserId: g.Key, Counts: counts, Total: g.Count());
      })
      .OrderByDescending(x => x.Total)
      .Take(TopWeeklyUsers)
      .ToList();

    var info = await ResolveUserInfoAsync(byUser.Select(u => u.UserId), ct);

    var series = byUser
      .Select(u => new WeeklyUserSeriesDto(
        u.UserId.ToString(),
        info.TryGetValue(u.UserId, out var i) ? (i.DisplayName ?? i.Email ?? Short(u.UserId)) : Short(u.UserId),
        u.Counts.ToList()))
      .ToList();

    return new WeeklyByUserDto(weekStart, series);
  }

  private async Task<Dictionary<Guid, (string? DisplayName, string? Email)>> ResolveUserInfoAsync(
    IEnumerable<Guid> userIds, CancellationToken ct)
  {
    var info = new Dictionary<Guid, (string? DisplayName, string? Email)>();
    foreach (var id in userIds.Distinct())
    {
      if (info.ContainsKey(id)) continue;
      var user = await _userRepository.GetByIdAsync(new UserId(id), ct);
      if (user != null) info[id] = (user.PrimaryDisplayName, user.PrimaryEmail);
    }
    return info;
  }

  private static string Short(Guid id) => id.ToString()[..8];

  private static TeamDashboardDto Empty(DateTime from, DateTime to) => new(
    from, to,
    new TeamKpisDto(0, 0, 0, 0),
    new List<WorkflowCountDto>(),
    new List<UserCompletedCountDto>(),
    new WeeklyByUserDto(from, new List<WeeklyUserSeriesDto>()));
}
