using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Queries.SprintPanel;

/// <summary>
/// Painel Jira: le a sprint ao vivo e devolve tudo agregado. A tela nao recalcula
/// nada — contagem, pontos, ritmo e retrabalho saem daqui prontos.
/// </summary>
/// <param name="UserId">Dono da credencial do tracker.</param>
/// <param name="ProjectId">Projeto do orquestrador, usado para achar a configuracao.</param>
/// <param name="Mode">Sprint corrente, sprint nomeada ou intervalo de datas.</param>
/// <param name="OnlyMine">Alternador Eu/Time do cabecalho.</param>
/// <param name="Team">Chave do time do combobox; sem valor, o primeiro time configurado.</param>
public record GetSprintPanelQuery(
  string UserId,
  Guid ProjectId,
  ESprintPanelFilterMode Mode = ESprintPanelFilterMode.CurrentSprint,
  string? SprintName = null,
  DateOnly? StartDate = null,
  DateOnly? EndDate = null,
  bool OnlyMine = false,
  string? Team = null) : IRequest<SprintPanelDto>;

/// <summary>Sprints disponiveis para o filtro, dos boards do time.</summary>
public record GetSprintOptionsQuery(string UserId, Guid ProjectId, string? Team = null)
  : IRequest<IReadOnlyList<SprintPanelSprintOptionDto>>;

/// <summary>Times do combobox do cabecalho.</summary>
public record GetSprintPanelTeamsQuery(Guid ProjectId) : IRequest<IReadOnlyList<SprintPanelTeamDto>>;
