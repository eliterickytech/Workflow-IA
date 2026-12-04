using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <inheritdoc cref="IActivityWorkspaceCleaner" />
public sealed class ActivityWorkspaceCleaner : IActivityWorkspaceCleaner
{
  private static readonly string[] MaterializedRoots = { ".ai", "data" };

  public void CleanRoots(string subProjectRootPath)
  {
    foreach (var root in MaterializedRoots)
    {
      var abs = Path.Combine(subProjectRootPath, root);
      if (Directory.Exists(abs))
        Directory.Delete(abs, recursive: true);
    }
  }
}
