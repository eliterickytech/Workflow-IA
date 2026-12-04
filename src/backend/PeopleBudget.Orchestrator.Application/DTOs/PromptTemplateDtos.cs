namespace PeopleBudget.Orchestrator.Application.DTOs;

public record PromptTemplateDto(
  string Id,
  string Name,
  string DisplayName,
  string Content,
  string Version,
  string Description,
  string GroupBy,
  string Tooltip,
  string CreatedBy,
  string? UpdatedBy,
  bool IsActive,
  DateTime CreatedAt,
  DateTime UpdatedAt)
{
  /// <summary>Projeto dono (RIC-87). Null = catalogo compartilhado.</summary>
  public Guid? ProjectId { get; init; }

  /// <summary>Escrita permitida ao usuario da sessao (RIC-191, CatalogWritePolicy).
  /// Carimbado pelas queries; o frontend liga/desliga Editar/Salvar por ele.</summary>
  public bool CanEdit { get; init; } = true;
}

public record CreatePromptTemplateRequest(
  string Name,
  string Content,
  string? DisplayName,
  string? GroupBy,
  string? Description,
  string? Tooltip,
  string? Version);

public record UpdatePromptTemplateRequest(
  string Name,
  string Content,
  string? DisplayName,
  string? GroupBy,
  string? Description,
  string? Tooltip,
  string? Version);
