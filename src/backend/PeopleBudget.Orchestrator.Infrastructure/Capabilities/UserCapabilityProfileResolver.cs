using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Capabilities;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Capabilities;

/// <summary>Implementacao do perfil de capacidades (RIC-201). Le somente o banco:
/// <c>users.projects[].settings.tracker/repository</c> (provider configurado, nunca
/// o segredo), o slug do projeto ativo e os grants de CLI do usuario.
///
/// Namespaces produzidos: <c>tracker:</c>, <c>repository:</c>, <c>project:</c> e
/// <c>harness:</c>. Qualquer falha vira <see cref="UserCapabilityProfile.Empty"/>
/// com aviso — falha segura, sem liberar o catalogo inteiro.</summary>
public sealed class UserCapabilityProfileResolver : IUserCapabilityProfileResolver
{
  private readonly IUserRepository _users;
  private readonly IProjectRepository _projects;
  private readonly IUserLlmGrants _grants;
  private readonly ILogger<UserCapabilityProfileResolver> _logger;

  public UserCapabilityProfileResolver(
    IUserRepository users,
    IProjectRepository projects,
    IUserLlmGrants grants,
    ILogger<UserCapabilityProfileResolver> logger)
  {
    _users = users;
    _projects = projects;
    _grants = grants;
    _logger = logger;
  }

  public async Task<UserCapabilityProfile> ResolveAsync(
    Guid userId,
    Guid projectId,
    CancellationToken ct = default)
  {
    try
    {
      var capabilities = new List<string>();

      var project = await _projects.GetByIdAsync(new ProjectId(projectId), ct);
      if (project is not null)
        capabilities.AddRange(ProjectCapabilityProfileResolver.Capabilities(project));

      var user = await _users.GetByIdAsync(new UserId(userId), ct);
      var membership = user?.Projects
        .FirstOrDefault(candidate => candidate.ProjectId.Value == projectId);

      var tracker = membership?.Settings?.Tracker;
      if (tracker is not null && project?.Tracker is null)
        capabilities.Add($"tracker:{tracker.Provider}");

      var repository = membership?.Settings?.Repository;
      if (repository is not null && project?.Repository is null)
        capabilities.Add($"repository:{repository.Provider}");

      foreach (var tool in await ResolveHarnessesAsync(userId, projectId, ct))
        capabilities.Add($"harness:{tool}");

      return UserCapabilityProfile.FromCapabilities(capabilities);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex,
        "Falha ao resolver o perfil de capacidades do usuario {UserId} no projeto {ProjectId}; seguindo apenas com itens universais.",
        userId, projectId);
      return UserCapabilityProfile.Empty;
    }
  }

  private async Task<IReadOnlyCollection<string>> ResolveHarnessesAsync(
    Guid userId,
    Guid projectId,
    CancellationToken ct)
  {
    var grants = await _grants.ForUserAsync(userId, projectId, ct);
    return grants
      .Select(grant => grant.CliTool)
      .Where(tool => !string.IsNullOrWhiteSpace(tool))
      .Select(tool => tool!)
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .ToList();
  }
}
