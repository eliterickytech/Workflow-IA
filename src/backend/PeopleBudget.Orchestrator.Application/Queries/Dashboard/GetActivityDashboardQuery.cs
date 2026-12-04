using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Activity;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Dashboard;

/// <summary>
/// Paineis de Atividades do Painel Workflow: concluidas por usuario (mes anterior x
/// corrente, agrupado por quem cadastrou a atividade) e as 5 ultimas atividades
/// cadastradas com o status atual.
///
/// <para>Escopo: o PROJETO ATIVO da sessao, para qualquer perfil, sem corte por squad nem
/// por quem cadastrou a atividade. O projeto e validado contra os projetos acessiveis:
/// fora deles nada aparece. Sem projeto ativo na sessao vale o escopo padrao de projetos
/// acessiveis.</para>
/// </summary>
/// <param name="ProjectId">Projeto ativo da sessao.</param>
public record GetActivityDashboardQuery(Guid? ProjectId = null) : IRequest<ActivityDashboardDto>;

public class GetActivityDashboardQueryHandler
  : IRequestHandler<GetActivityDashboardQuery, ActivityDashboardDto>
{
  private const int RecentLimit = 5;
  private readonly IActivityRepository _repository;
  private readonly IUserRepository _userRepository;
  private readonly ICurrentUserService _currentUser;

  public GetActivityDashboardQueryHandler(
    IActivityRepository repository,
    IUserRepository userRepository,
    ICurrentUserService currentUser)
  {
    _repository = repository;
    _userRepository = userRepository;
    _currentUser = currentUser;
  }

  public async Task<ActivityDashboardDto> Handle(GetActivityDashboardQuery query, CancellationToken ct)
  {
    var now = DateTime.UtcNow;
    var currentMonthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
    var previousMonthStart = currentMonthStart.AddMonths(-1);

    var scope = await _currentUser.GetProjectScopeAsync(query.ProjectId ?? _currentUser.ActiveProjectId, ct);

    var completed = await _repository.GetCompletedSinceAsync(previousMonthStart, ct);
    if (!scope.AllProjects)
      completed = completed.Where(a => scope.Allows(a.ProjectId)).ToList();

    var groups = completed
      .GroupBy(a => string.IsNullOrWhiteSpace(a.CreatedBy.ToString()) ? "Desconhecido" : a.CreatedBy.ToString())
      .Select(g => new
      {
        UserId = g.Key,
        Previous = g.Count(a => a.LastExecutionCompletedAt >= previousMonthStart && a.LastExecutionCompletedAt < currentMonthStart),
        Current = g.Count(a => a.LastExecutionCompletedAt >= currentMonthStart)
      })
      .ToList();

    var userInfo = new Dictionary<string, (string? DisplayName, string? Email)>(StringComparer.OrdinalIgnoreCase);
    foreach (var grp in groups)
    {
      if (!Guid.TryParse(grp.UserId, out var guid)) continue;
      var user = await _userRepository.GetByIdAsync(new UserId(guid), ct);
      if (user != null) userInfo[grp.UserId] = (user.PrimaryDisplayName, user.PrimaryEmail);
    }

    var byUser = groups
      .Select(g => new UserActivityCountDto(
        User:          g.UserId,
        PreviousMonth: g.Previous,
        CurrentMonth:  g.Current,
        DisplayName:   userInfo.TryGetValue(g.UserId, out var info) ? info.DisplayName : null,
        Email:         userInfo.TryGetValue(g.UserId, out var info2) ? info2.Email : null))
      .OrderByDescending(u => u.CurrentMonth)
      .ThenByDescending(u => u.PreviousMonth)
      .ToList();

    var recentFetch = RecentFetchSize(!scope.AllProjects);
    var recentEntities = (await _repository.GetRecentAsync(recentFetch, ct))
      .Where(a => scope.AllProjects || scope.Allows(a.ProjectId))
      .Take(RecentLimit)
      .ToList();
    var recent = recentEntities
      .Select(a => new RecentActivityDto(
        a.Code,
        a.Title,
        ExecutionStatusCatalog.GetEnumNameOrNull(a.LastExecutionStatusId) ?? "Pending",
        a.CreatedAt,
        a.CreatedBy.ToString()))
      .ToList();

    return new ActivityDashboardDto(byUser, recent);
  }

  /// <summary>
  /// Quantas atividades pedir ao banco para as "5 mais recentes". O corte por projeto roda
  /// em memoria sobre o que voltou, entao buscar exatamente 5 devolve menos de 5 assim que
  /// o filtro descarta algo. A folga de 10x cobre esse caso.
  /// </summary>
  private static int RecentFetchSize(bool filtered) => filtered ? RecentLimit * 10 : RecentLimit;
}
