using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

// RIC-63 T08: o resolver honra o RepoRoot configurado quando tem .ai/ e nunca
// devolve um caminho configurado invalido (cai no walk-up / degrada para null).
public class RepoRootResolverTests
{
  private static RepoRootResolver Build(string? repoRoot)
    => new(Options.Create(new CatalogSyncSettings { RepoRoot = repoRoot }));

  [Fact]
  public void Resolve_UsesConfiguredRoot_WhenItHasAiDir()
  {
    var tmp = Directory.CreateTempSubdirectory().FullName;
    try
    {
      Directory.CreateDirectory(Path.Combine(tmp, ".ai"));
      Assert.Equal(Path.GetFullPath(tmp), Build(tmp).Resolve());
    }
    finally { Directory.Delete(tmp, true); }
  }

  [Fact]
  public void Resolve_DoesNotReturnConfiguredRoot_WhenItLacksAiDir()
  {
    var tmp = Directory.CreateTempSubdirectory().FullName; // sem .ai/
    try
    {
      Assert.NotEqual(Path.GetFullPath(tmp), Build(tmp).Resolve());
    }
    finally { Directory.Delete(tmp, true); }
  }
}
