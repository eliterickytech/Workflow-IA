using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Queries.SprintPanel;

public class GetSprintOptionsQueryHandler
  : IRequestHandler<GetSprintOptionsQuery, IReadOnlyList<SprintPanelSprintOptionDto>>
{
  private readonly IJiraSprintReader _reader;
  private readonly ISprintPanelSettingsProvider _settings;

  public GetSprintOptionsQueryHandler(
    IJiraSprintReader reader, ISprintPanelSettingsProvider settings)
  {
    _reader = reader;
    _settings = settings;
  }

  public async Task<IReadOnlyList<SprintPanelSprintOptionDto>> Handle(
    GetSprintOptionsQuery query, CancellationToken ct)
  {
    var settings = await _settings.GetAsync(query.ProjectId, ct);
    var sprints = await _reader.GetSprintOptionsAsync(
      query.UserId, settings.ProjectKey, ct, settings.ResolveTeam(query.Team).BoardIds);

    return [.. sprints.Select(s => new SprintPanelSprintOptionDto(
      s.Id, s.Name, s.State, s.StartDate, s.EndDate))];
  }
}

public class GetSprintPanelTeamsQueryHandler
  : IRequestHandler<GetSprintPanelTeamsQuery, IReadOnlyList<SprintPanelTeamDto>>
{
  private readonly ISprintPanelSettingsProvider _settings;

  public GetSprintPanelTeamsQueryHandler(ISprintPanelSettingsProvider settings) => _settings = settings;

  public async Task<IReadOnlyList<SprintPanelTeamDto>> Handle(GetSprintPanelTeamsQuery query, CancellationToken ct)
  {
    var settings = await _settings.GetAsync(query.ProjectId, ct);
    return [.. settings.EffectiveTeams.Select(t => new SprintPanelTeamDto(t.Key, t.Name))];
  }
}
