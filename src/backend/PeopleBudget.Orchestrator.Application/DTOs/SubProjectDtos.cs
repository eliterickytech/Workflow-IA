namespace PeopleBudget.Orchestrator.Application.DTOs;

public record SubProjectDto(
  string Id,
  string Name,
  string? DisplayName,
  string Description,
  string ProjectId,
  string? TechnologyId,
  string? RepoPath,
  bool IsActive,
  DateTime CreatedAt,
  string CreatedBy,
  List<SubProjectInstructionDto> Instructions,
  List<SubProjectDiagramDto> Diagrams,
  string? StackKey,
  bool IsDefault = false)
{
  /// <summary>Escrita permitida ao usuario da sessao (RIC-191, CatalogWritePolicy):
  /// Admin Global ou admin do projeto dono. Carimbado pelas queries; o frontend
  /// liga/desliga Editar/Salvar por ele.</summary>
  public bool CanEdit { get; init; } = true;
}

public record SubProjectInstructionDto(
  string Id,
  string Category,
  string Title,
  string Content,
  int Order);

public record SubProjectDiagramDto(
  string Id,
  string Name,
  string Content,
  string Format);

public record CreateSubProjectRequest(
  string Name,
  string? DisplayName,
  string Description,
  string ProjectId,
  string? TechnologyId,
  string? RepoPath);

public record UpdateSubProjectRequest(
  string Name,
  string? DisplayName,
  string Description,
  string? TechnologyId,
  string? RepoPath);

public record SetSubProjectStackKeyRequest(
  string? StackKey);

public record AddSubProjectInstructionRequest(
  string Category,
  string Title,
  string Content,
  int Order);

public record UpdateSubProjectInstructionRequest(
  string Category,
  string Title,
  string Content,
  int Order);

public record ReorderSubProjectInstructionsRequest(
  List<string> OrderedIds);

public record AddSubProjectDiagramRequest(
  string Name,
  string Content,
  string Format);

public record UpdateSubProjectDiagramRequest(
  string Name,
  string Content,
  string Format);
