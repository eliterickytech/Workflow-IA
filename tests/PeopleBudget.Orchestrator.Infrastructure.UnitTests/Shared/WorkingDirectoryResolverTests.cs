using PeopleBudget.Orchestrator.Shared.IO;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Shared;

/// <summary>
/// Cobre o WorkingDirectoryResolver (mecanismo unico do CWD de spawn de CLIs): o primeiro
/// candidato EXISTENTE vence, candidatos vazios/inexistentes sao pulados e, sem candidato
/// utilizavel, cai na cadeia raiz-do-repo -> cwd do processo.
/// </summary>
public sealed class WorkingDirectoryResolverTests : IDisposable
{
  private readonly string _sandbox = Directory.CreateTempSubdirectory("pb-wd-resolver-").FullName;

  public void Dispose()
  {
    try { Directory.Delete(_sandbox, recursive: true); }
    catch (IOException) { }
    catch (UnauthorizedAccessException) { }
  }

  private string CreateDirectory(string name)
    => Directory.CreateDirectory(Path.Combine(_sandbox, name)).FullName;

  [Fact]
  public void Resolve_FirstExistingCandidate_Wins()
  {
    var first = CreateDirectory("first");
    var second = CreateDirectory("second");

    Assert.Equal(first, WorkingDirectoryResolver.Resolve(first, second));
  }

  [Fact]
  public void Resolve_SkipsBlankAndMissingCandidates()
  {
    var missing = Path.Combine(_sandbox, "nao-existe");
    var existing = CreateDirectory("existing");

    Assert.Equal(existing, WorkingDirectoryResolver.Resolve(null, "  ", missing, existing));
  }

  [Fact]
  public void Resolve_NoUsableCandidate_FallsBackToRepoRootThenCwd()
  {
    var expected = RepositoryRootLocator.TryLocate() ?? Directory.GetCurrentDirectory();

    Assert.Equal(expected, WorkingDirectoryResolver.Resolve(Path.Combine(_sandbox, "nada")));
  }
}
