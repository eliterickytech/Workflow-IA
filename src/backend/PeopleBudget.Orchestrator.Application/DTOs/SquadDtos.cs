namespace PeopleBudget.Orchestrator.Application.DTOs;

public record SquadDto(
  string Id,
  string Name,
  string Slug,
  string? Description,
  string? ProjectId,
  bool IsActive,
  DateTime CreatedAt,
  DateTime? UpdatedAt);

/// <param name="ProjectId">Projeto da squad. <c>null</c> = projeto ativo do token (legado);
/// texto vazio = squad global (so Administrador Global); Guid = esse projeto.</param>
public record CreateSquadRequest(
  string Name,
  string? Slug = null,
  string? Description = null,
  string? ProjectId = null);

/// <param name="ProjectId">Projeto da squad. <c>null</c> preserva o atual; texto vazio torna a
/// squad global (so Administrador Global); Guid = associa a esse projeto.</param>
public record UpdateSquadRequest(
  string? Name = null,
  string? Description = null,
  bool? IsActive = null,
  string? ProjectId = null);

public record RoiSettingsDto(
  decimal HourlyRateUsd,
  Dictionary<string, decimal> ManualHoursPerWorkflow,
  DateTime UpdatedAt,
  string? UpdatedBy);

public record UpdateRoiSettingsRequest(
  decimal? HourlyRateUsd,
  Dictionary<string, decimal>? ManualHoursPerWorkflow);
