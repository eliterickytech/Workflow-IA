using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Hooks;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.Hooks;

/// <summary>Agrega os hook-events dos ultimos N dias por hook (painel de
/// efetividade RIC-51): disparos, warns, blocks, duracao media, ultimo disparo, media de disparos
/// por atividade e a serie diaria.
/// Com <paramref name="ProjectId"/>, so os eventos daquele projeto.</summary>
public record GetHookStatsQuery(int Days, Guid? ProjectId = null) : IRequest<HookStatsResponse>;

public class GetHookStatsQueryHandler : IRequestHandler<GetHookStatsQuery, HookStatsResponse>
{
  private readonly IHookEventRepository _repository;

  public GetHookStatsQueryHandler(IHookEventRepository repository)
  {
    _repository = repository;
  }

  public async Task<HookStatsResponse> Handle(GetHookStatsQuery query, CancellationToken ct)
  {
    var days = query.Days <= 0 ? 30 : Math.Min(query.Days, 365);
    var since = DateTime.UtcNow.AddDays(-days);

    var events = await _repository.ListSinceAsync(since, query.ProjectId, ct);

    var totalActivities = events
      .Where(e => e.ExecutionId is not null)
      .Select(e => e.ExecutionId!)
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .Count();
    var firstDay = DateTime.UtcNow.Date.AddDays(1 - days);

    var hooks = events
      .GroupBy(e => e.HookName)
      .Select(g => new HookStatDto(
        HookName: g.Key,
        Fires: g.Count(),
        Oks: g.Count(e => e.Status == "ok"),
        Warns: g.Count(e => e.Status == "warn"),
        Blocks: g.Count(e => e.Status == "block"),
        AvgDurationMs: Math.Round(g.Average(e => e.DurationMs), 1),
        LastFireAt: g.Max(e => (DateTime?)e.CreatedAt),
        ActivityFires: g.Count(e => e.ExecutionId is not null),
        PerActivity: totalActivities == 0 ? 0 : Math.Round((double)g.Count(e => e.ExecutionId is not null) / totalActivities, 2),
        Daily: Daily(g, firstDay, days)))
      .OrderByDescending(h => h.Blocks + h.Warns)
      .ThenByDescending(h => h.Fires)
      .ThenBy(h => h.HookName)
      .ToList();

    return new HookStatsResponse(days, events.Count, hooks, totalActivities);
  }

  /// <summary>Disparos por dia (UTC) da janela; o primeiro dia, parcial, junta o que veio antes dele.</summary>
  private static int[] Daily(IEnumerable<HookEvent> events, DateTime firstDay, int days)
  {
    var counts = new int[days];
    foreach (var e in events)
      counts[Math.Clamp((int)(e.CreatedAt.Date - firstDay).TotalDays, 0, days - 1)]++;
    return counts;
  }
}
