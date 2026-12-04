using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <inheritdoc cref="IRepoRootResolver" />
public sealed class RepoRootResolver : IRepoRootResolver
{
  private readonly Lazy<string?> _resolved;

  public RepoRootResolver(IOptions<CatalogSyncSettings> options)
  {
    var configured = options.Value.RepoRoot;
    _resolved = new Lazy<string?>(() => ResolveCore(configured));
  }

  public string? Resolve() => _resolved.Value;

  private static string? ResolveCore(string? configured)
  {
    if (!string.IsNullOrWhiteSpace(configured) && HasAiDir(configured))
      return Path.GetFullPath(configured);

    foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
    {
      var dir = new DirectoryInfo(start);
      while (dir is not null)
      {
        if (HasAiDir(dir.FullName))
          return dir.FullName;
        dir = dir.Parent;
      }
    }

    return null;
  }

  private static bool HasAiDir(string root)
    => Directory.Exists(Path.Combine(root, ".ai"));
}
