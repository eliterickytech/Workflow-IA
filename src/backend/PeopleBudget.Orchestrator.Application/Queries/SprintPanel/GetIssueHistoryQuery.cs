using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Queries.SprintPanel;

/// <summary>
/// Historico das issues informadas: responsavel anterior e ha quantos dias o status nao muda.
/// Consulta separada do painel de proposito — os dois dados so existem no changelog do Jira,
/// que vem inteiro por issue e e caro de trazer no carregamento da tela.
/// </summary>
/// <param name="IssueKeys">Chaves das issues visiveis na tabela.</param>
public sealed record GetIssueHistoryQuery(
  string UserId,
  Guid ProjectId,
  IReadOnlyCollection<string> IssueKeys)
  : IRequest<IReadOnlyDictionary<string, SprintPanelIssueHistoryDto>>;

public class GetIssueHistoryQueryHandler
  : IRequestHandler<GetIssueHistoryQuery, IReadOnlyDictionary<string, SprintPanelIssueHistoryDto>>
{
  private readonly IJiraSprintReader _reader;
  private readonly ISprintPanelSettingsProvider _settings;
  private readonly TimeProvider _clock;

  public GetIssueHistoryQueryHandler(
    IJiraSprintReader reader, ISprintPanelSettingsProvider settings, TimeProvider clock)
  {
    _reader = reader;
    _settings = settings;
    _clock = clock;
  }

  public async Task<IReadOnlyDictionary<string, SprintPanelIssueHistoryDto>> Handle(
    GetIssueHistoryQuery query, CancellationToken ct)
  {
    if (query.IssueKeys.Count == 0)
      return new Dictionary<string, SprintPanelIssueHistoryDto>();

    var settings = await _settings.GetAsync(query.ProjectId, ct);
    var raw = await _reader.GetIssueHistoryAsync(
      query.UserId, settings.ProjectKey, query.IssueKeys, ct);

    var nowUtc = _clock.GetUtcNow().UtcDateTime;
    return raw.ToDictionary(
      entry => entry.Key,
      entry => new SprintPanelIssueHistoryDto(
        entry.Value.PreviousAssignee,
        DaysInStatus(entry.Value.StatusChangedAt, nowUtc)),
      StringComparer.OrdinalIgnoreCase);
  }

  /// <summary>Dias corridos desde a ultima mudanca de status. Data no futuro (relogio do
  /// Jira adiantado) vira zero em vez de negativo — a tabela mostraria "-1 dias".</summary>
  private static int? DaysInStatus(DateTime? statusChangedAt, DateTime nowUtc)
  {
    if (statusChangedAt is not { } changed) return null;
    var days = (nowUtc.Date - changed.ToUniversalTime().Date).Days;
    return days < 0 ? 0 : days;
  }
}
