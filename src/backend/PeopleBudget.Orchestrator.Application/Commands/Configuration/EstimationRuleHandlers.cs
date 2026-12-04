using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Application.Queries.Estimation;

namespace PeopleBudget.Orchestrator.Application.Commands.Configuration;

public class EstimationRuleHandlers :
  IRequestHandler<GetEstimationRuleQuery, EstimationRuleDto>,
  IRequestHandler<UpdateEstimationRuleCommand, EstimationRuleDto>
{
  private static readonly HashSet<string> AllowedUnits = new(StringComparer.OrdinalIgnoreCase)
  {
    "points", "hours", "days",
  };

  private readonly IProjectSettingsRepository _repository;

  public EstimationRuleHandlers(IProjectSettingsRepository repository)
  {
    _repository = repository;
  }

  public async Task<EstimationRuleDto> Handle(GetEstimationRuleQuery q, CancellationToken ct)
    => ToDto(await GetOrDefaultAsync(q.ProjectId, ct));

  public async Task<EstimationRuleDto> Handle(UpdateEstimationRuleCommand cmd, CancellationToken ct)
  {
    var current = await GetOrDefaultAsync(cmd.ProjectId, ct);
    var req = cmd.Request;

    if (!string.IsNullOrWhiteSpace(req.Unit))
    {
      var normalized = req.Unit.Trim().ToLowerInvariant();
      if (!AllowedUnits.Contains(normalized))
        throw new ArgumentException("Unit deve ser 'points', 'hours' ou 'days'.");
      current.Unit = normalized;
    }

    if (req.HoursPerPoint.HasValue)
    {
      if (req.HoursPerPoint.Value <= 0)
        throw new ArgumentException("HoursPerPoint deve ser maior que zero.");
      current.HoursPerPoint = req.HoursPerPoint.Value;
    }

    if (req.DaysPerPoint.HasValue)
    {
      if (req.DaysPerPoint.Value <= 0)
        throw new ArgumentException("DaysPerPoint deve ser maior que zero.");
      current.DaysPerPoint = req.DaysPerPoint.Value;
    }

    current.UpdatedBy = cmd.ActorUserId;
    await _repository.UpsertEstimationAsync(cmd.ProjectId, current, ct);
    return ToDto(current);
  }

  private async Task<EstimationRule> GetOrDefaultAsync(Guid projectId, CancellationToken ct)
    => (await _repository.GetByProjectAsync(projectId, ct))?.Rule.Estimation ?? new EstimationRule();

  private static EstimationRuleDto ToDto(EstimationRule r) => new(
    r.Unit, r.HoursPerPoint, r.DaysPerPoint, r.UpdatedAt, r.UpdatedBy?.ToString());
}
