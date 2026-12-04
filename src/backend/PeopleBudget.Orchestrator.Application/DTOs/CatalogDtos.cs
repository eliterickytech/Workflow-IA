namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>
/// Item de catalogo (status / role) com schema uniforme para popular dropdowns
/// do Portal Admin. Mesmo shape para `execution_statuses` e `project_roles`.
/// </summary>
public record CatalogItemDto(
  string Id,
  string Code,
  string Name,
  string Description,
  int Order,
  string Color,
  string EnumValue);
