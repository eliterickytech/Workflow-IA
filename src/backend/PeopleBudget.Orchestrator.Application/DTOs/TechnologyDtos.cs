namespace PeopleBudget.Orchestrator.Application.DTOs;

public record TechnologyDto(
  string Id,
  string Name,
  string? Description,
  string? Color,
  string? Icon,
  bool IsActive,
  DateTime CreatedAt,
  DateTime? UpdatedAt);

public record CreateTechnologyRequest(
  string Name,
  string? Description = null,
  string? Color = null,
  string? Icon = null);

public record UpdateTechnologyRequest(
  string? Name = null,
  string? Description = null,
  string? Color = null,
  string? Icon = null,
  bool? IsActive = null);
