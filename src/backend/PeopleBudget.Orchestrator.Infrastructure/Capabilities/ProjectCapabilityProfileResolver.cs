using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Capabilities;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Capabilities;

/// <inheritdoc cref="IProjectCapabilityProfileResolver"/>
public sealed class ProjectCapabilityProfileResolver : IProjectCapabilityProfileResolver
{
  private readonly IProjectRepository _projects;
  private readonly ILogger<ProjectCapabilityProfileResolver> _logger;

  public ProjectCapabilityProfileResolver(IProjectRepository projects, ILogger<ProjectCapabilityProfileResolver> logger)
  {
    _projects = projects;
    _logger = logger;
  }

  public async Task<UserCapabilityProfile> ResolveAsync(Guid projectId, CancellationToken ct = default)
  {
    try
    {
      var project = await _projects.GetByIdAsync(new ProjectId(projectId), ct);
      if (project is null)
        return UserCapabilityProfile.Empty;

      return UserCapabilityProfile.FromCapabilities(Capabilities(project));
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex,
        "Falha ao resolver o perfil de capacidades do projeto {ProjectId}; seguindo apenas com itens universais.",
        projectId);
      return UserCapabilityProfile.Empty;
    }
  }

  /// <summary>Capacidades declaradas no cadastro do projeto. PURA: o perfil do usuario a reusa e
  /// soma o que e da pessoa (harness, e o tracker/repositorio da configuracao pessoal quando o
  /// projeto nao declarou o seu).</summary>
  public static IReadOnlyList<string> Capabilities(Domain.Aggregates.Project.Project project)
  {
    var capabilities = new List<string>();
    if (!string.IsNullOrWhiteSpace(project.Slug))
      capabilities.Add($"project:{project.Slug}");
    if (project.Tracker is { } tracker)
      capabilities.Add($"tracker:{tracker}");
    if (project.Repository is { } repository)
      capabilities.Add($"repository:{repository}");
    return capabilities;
  }
}
