namespace PeopleBudget.Orchestrator.Application.DTOs;


public record HookEventDto(
  string Id,
  string HookName,
  string Status,
  string? Output,
  string? Error,
  DateTime StartedAt,
  DateTime CompletedAt,
  int DurationMs,
  string? ExecutionId,
  string? SessionId,
  DateTime CreatedAt);

/// <summary>Agregado por hook na janela do painel.</summary>
/// <param name="ActivityFires">Disparos dentro de uma atividade (evento com execucao).</param>
/// <param name="PerActivity">Media de disparos por atividade: <paramref name="ActivityFires"/> sobre
/// as atividades do projeto no periodo (<see cref="HookStatsResponse.TotalActivities"/>). Por usar o
/// mesmo denominador em todos os hooks, a soma da coluna da a media do conjunto.</param>
/// <param name="Daily">Disparos por dia, do mais antigo ao de hoje (um item por dia da janela).</param>
public record HookStatDto(
  string HookName,
  int Fires,
  int Oks,
  int Warns,
  int Blocks,
  double AvgDurationMs,
  DateTime? LastFireAt,
  int ActivityFires = 0,
  double PerActivity = 0,
  IReadOnlyList<int>? Daily = null);

/// <param name="TotalActivities">Atividades (execucoes distintas) com algum hook disparado no periodo.</param>
public record HookStatsResponse(
  int Days,
  int TotalEvents,
  IReadOnlyList<HookStatDto> Hooks,
  int TotalActivities = 0);

