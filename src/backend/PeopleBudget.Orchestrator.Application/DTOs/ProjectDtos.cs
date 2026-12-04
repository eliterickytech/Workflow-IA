namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary><see cref="Tracker"/> e <see cref="Repository"/> (RIC-281) sao os nomes dos enums
/// <c>ETrackerProvider</c> e <c>ERepositoryProvider</c> (ex.: <c>Jira</c>, <c>AzureDevOps</c>);
/// nulo = nao declarado pelo projeto.</summary>
public record ProjectDto(
  string Id,
  string Name,
  string Slug,
  string Description,
  bool IsActive,
  DateTime CreatedAt,
  string CreatedBy,
  string? Tracker = null,
  string? Repository = null);

public record CreateProjectRequest(
  string Name,
  string Slug,
  string Description)
{
  /// <summary>Rastreador do projeto (nome do enum <c>ETrackerProvider</c>). Opcional.</summary>
  public string? Tracker { get; init; }

  /// <summary>Provedor de repositorio do projeto (nome do enum <c>ERepositoryProvider</c>). Opcional.</summary>
  public string? Repository { get; init; }
}

public record UpdateProjectRequest(
  string Name,
  string Description)
{
  /// <summary>Rastreador do projeto. Nulo preserva o atual; texto vazio limpa.</summary>
  public string? Tracker { get; init; }

  /// <summary>Provedor de repositorio do projeto. Nulo preserva o atual; texto vazio limpa.</summary>
  public string? Repository { get; init; }
}
