using PeopleBudget.Orchestrator.Shared.IO;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Shared;

/// <summary>
/// Cobre o RepositoryRootLocator (resolvedor UNICO da raiz AGENTS.md + .ai/ que substituiu
/// as 4 copias divergentes): acha a raiz subindo a arvore a partir de qualquer semente,
/// exige os DOIS marcadores, ignora sementes vazias e tolera separador final.
/// </summary>
public sealed class RepositoryRootLocatorTests : IDisposable
{
  private readonly string _sandbox = Directory.CreateTempSubdirectory("pb-root-locator-").FullName;

  public void Dispose()
  {
    try { Directory.Delete(_sandbox, recursive: true); }
    catch (IOException) { }
    catch (UnauthorizedAccessException) { }
  }

  private string CreateRepoRoot(string name)
  {
    var root = Directory.CreateDirectory(Path.Combine(_sandbox, name)).FullName;
    File.WriteAllText(Path.Combine(root, RepositoryRootLocator.MarkerFile), "# bootstrap");
    Directory.CreateDirectory(Path.Combine(root, RepositoryRootLocator.MarkerDirectory));
    return root;
  }

  [Fact]
  public void TryLocate_FromNestedDirectory_ClimbsToTheRoot()
  {
    var root = CreateRepoRoot("repo");
    var nested = Directory.CreateDirectory(Path.Combine(root, "src", "backend")).FullName;

    Assert.Equal(root, RepositoryRootLocator.TryLocate(nested));
  }

  [Fact]
  public void TryLocate_NoMarkersAnywhere_ReturnsNull()
  {
    var plain = Directory.CreateDirectory(Path.Combine(_sandbox, "plain", "deep")).FullName;

    Assert.Null(RepositoryRootLocator.TryLocate(plain));
  }

  [Fact]
  public void TryLocate_MarkerFileWithoutAiDirectory_IsNotARoot()
  {
    var half = Directory.CreateDirectory(Path.Combine(_sandbox, "half")).FullName;
    File.WriteAllText(Path.Combine(half, RepositoryRootLocator.MarkerFile), "# so o arquivo");

    Assert.Null(RepositoryRootLocator.TryLocate(half));
  }

  [Fact]
  public void TryLocate_SkipsEmptySeeds_AndUsesTheFirstThatResolves()
  {
    var root = CreateRepoRoot("repo-b");
    var nested = Directory.CreateDirectory(Path.Combine(root, "x")).FullName;

    Assert.Equal(root, RepositoryRootLocator.TryLocate(null, string.Empty, "   ", nested));
  }

  [Fact]
  public void TryLocate_TrailingSeparatorSeed_StillResolves()
  {
    var root = CreateRepoRoot("repo-c");

    Assert.Equal(root, RepositoryRootLocator.TryLocate(root + Path.DirectorySeparatorChar));
  }

  [Fact]
  public void IsRepositoryRoot_RequiresBothMarkers()
  {
    var root = CreateRepoRoot("repo-d");

    Assert.True(RepositoryRootLocator.IsRepositoryRoot(root));
    Assert.False(RepositoryRootLocator.IsRepositoryRoot(_sandbox));
  }
}
