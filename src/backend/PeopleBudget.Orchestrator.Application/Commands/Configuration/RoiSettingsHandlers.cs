using MediatR;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Application.Queries.Roi;

namespace PeopleBudget.Orchestrator.Application.Commands.Configuration;

public class RoiSettingsHandlers :
  IRequestHandler<GetRoiSettingsQuery, RoiSettingsDto>,
  IRequestHandler<UpdateRoiSettingsCommand, RoiSettingsDto>
{
  private readonly IProjectSettingsRepository _repository;
  private readonly RoiOptions _fallback;

  public RoiSettingsHandlers(IProjectSettingsRepository repository, IOptions<RoiOptions> fallback)
  {
    _repository = repository;
    _fallback = fallback.Value;
  }

  public async Task<RoiSettingsDto> Handle(GetRoiSettingsQuery q, CancellationToken ct)
    => ToDto(await GetOrFallbackAsync(q.ProjectId, ct));

  public async Task<RoiSettingsDto> Handle(UpdateRoiSettingsCommand cmd, CancellationToken ct)
  {
    var current = await GetOrFallbackAsync(cmd.ProjectId, ct);
    if (cmd.Request.HourlyRateUsd.HasValue)
    {
      if (cmd.Request.HourlyRateUsd.Value <= 0)
        throw new ArgumentException("HourlyRateUsd deve ser maior que zero.");
      current.HourlyRateUsd = cmd.Request.HourlyRateUsd.Value;
    }
    if (cmd.Request.ManualHoursPerWorkflow != null)
    {
      current.ManualHoursPerWorkflow = cmd.Request.ManualHoursPerWorkflow
        .ToDictionary(kv => kv.Key.ToLowerInvariant(), kv => kv.Value);
    }
    current.UpdatedBy = cmd.ActorUserId;
    await _repository.UpsertRoiAsync(cmd.ProjectId, current, ct);
    return ToDto(current);
  }

  private async Task<RoiSettings> GetOrFallbackAsync(Guid projectId, CancellationToken ct)
  {
    var stored = (await _repository.GetByProjectAsync(projectId, ct))?.Roi;
    if (stored != null) return stored;
    return new RoiSettings
    {
      HourlyRateUsd = _fallback.HourlyRateUsd,
      ManualHoursPerWorkflow = new Dictionary<string, decimal>(
        _fallback.ManualHoursPerWorkflow, StringComparer.OrdinalIgnoreCase)
    };
  }

  private static RoiSettingsDto ToDto(RoiSettings s) => new(
    s.HourlyRateUsd, s.ManualHoursPerWorkflow, s.UpdatedAt, s.UpdatedBy?.ToString());
}
