using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Tools;

/// <summary>Adaptador sobre <see cref="HookEnvironment.ProjectRoot"/>.</summary>
public sealed class ProjectPaths : IProjectPaths
{
  public string Root => HookEnvironment.ProjectRoot();

  public string Slug => HookEnvironment.ProjectSlug();
}
