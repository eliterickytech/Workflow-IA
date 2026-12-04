using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.Dashboard;

/// <summary>
/// Atividades da semana corrente (segunda a domingo), dia a dia, com os
/// numeros da semana anterior alinhados por dia da semana para comparativo.
/// </summary>
public record GetWeeklyActivityQuery(string? OwnerUserId = null) : IRequest<WeeklyActivityDto>;

public class GetWeeklyActivityQueryHandler
  : IRequestHandler<GetWeeklyActivityQuery, WeeklyActivityDto>
{
  private static readonly string[] WeekdayLabels =
    { "Seg", "Ter", "Qua", "Qui", "Sex", "Sab", "Dom" };

  private readonly IWorkflowExecutionRepository _repository;
  private readonly IActivityRepository _activities;
  private readonly ICurrentUserService _currentUser;

  public GetWeeklyActivityQueryHandler(
    IWorkflowExecutionRepository repository,
    IActivityRepository activities,
    ICurrentUserService currentUser)
  {
    _repository = repository;
    _activities = activities;
    _currentUser = currentUser;
  }

  public async Task<WeeklyActivityDto> Handle(GetWeeklyActivityQuery query, CancellationToken ct)
  {
    var now = DateTime.UtcNow;
    var today = now.Date;

    var offsetToMonday = ((int)today.DayOfWeek + 6) % 7;
    var weekStart = today.AddDays(-offsetToMonday);
    var previousWeekStart = weekStart.AddDays(-7);

    var teamActivityIds = await TeamActivityScope.ResolveActivityIdsAsync(_currentUser, _activities, ct);
    var executions = await _repository.GetForMetricsAsync(
      previousWeekStart, now, query.OwnerUserId, teamActivityIds, ct: ct);

    var scope = await _currentUser.GetProjectScopeAsync(null, ct);
    if (!scope.AllProjects)
      executions = executions.Where(e => e.ProjectId is { } pid && scope.Allows(pid)).ToList();

    var byDay = executions
      .GroupBy(e => e.StartedAt.Date)
      .ToDictionary(
        g => g.Key,
        g => (Count: g.Count(), Cost: Math.Round(g.Sum(e => e.TotalCostUsd), 2)));

    var days = Enumerable.Range(0, 7).Select(i =>
    {
      var currentDay = weekStart.AddDays(i);
      var previousDay = previousWeekStart.AddDays(i);
      var cur = byDay.TryGetValue(currentDay, out var c) ? c : (Count: 0, Cost: 0m);
      var prev = byDay.TryGetValue(previousDay, out var p) ? p : (Count: 0, Cost: 0m);
      return new WeekPointDto(
        WeekdayLabels[i], currentDay,
        cur.Count, cur.Cost,
        prev.Count, prev.Cost);
    }).ToList();

    return new WeeklyActivityDto(weekStart, previousWeekStart, days);
  }
}
