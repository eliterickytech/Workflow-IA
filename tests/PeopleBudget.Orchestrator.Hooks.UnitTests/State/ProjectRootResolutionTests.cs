using PeopleBudget.Orchestrator.Hooks.Infrastructure;
using Xunit;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.State;

/// <summary>
/// RIC-220. A cadeia de resolucao da raiz do repositorio. O que precisa ficar provado:
/// (a) o workspace materializado (RIC-219) e usado quando nada mais aponta para o repo;
/// (b) um candidato COM .ai/ vence um que apenas existe — apontar para pasta sem
/// catalogo faz o hook decidir com config inexistente, em silencio;
/// (c) nenhum caminho novo REGRIDE o comportamento antigo.
/// </summary>
public class ProjectRootResolutionTests : IDisposable
{
  private readonly string _temp = Path.Combine(Path.GetTempPath(), $"pb-root-{Guid.NewGuid():N}");

  private string Repo(string name)
  {
    var path = Path.Combine(_temp, name);
    Directory.CreateDirectory(Path.Combine(path, ".ai"));
    return path;
  }

  private string BareFolder(string name)
  {
    var path = Path.Combine(_temp, name);
    Directory.CreateDirectory(path);
    return path;
  }

  [Fact]
  public void HarnessVariableWins_WhenItPointsToARealRepository()
  {
    var harness = Repo("harness");
    var other = Repo("outro");

    Assert.Equal(harness, HookEnvironment.Resolve(harness, other, () => null, other));
  }

  [Fact]
  public void ExecutableTreeWins_OverHarnessVariableWithoutAiFolder()
  {
    var bare = BareFolder("sem-ai");
    var repo = Repo("repo");
    var inside = Path.Combine(repo, "bin");
    Directory.CreateDirectory(inside);

    Assert.Equal(repo, HookEnvironment.Resolve(bare, inside, () => null, _temp));
  }

  [Fact]
  public void WorkspaceFileIsUsed_WhenNothingElsePointsToTheRepository()
  {
    var repo = Repo("repo");
    var orphanExecutable = BareFolder("fora");

    Assert.Equal(repo, HookEnvironment.Resolve(null, orphanExecutable, () => repo, orphanExecutable));
  }

  [Fact]
  public void WorkspaceFileIsIgnored_WhenItsPathLostTheAiFolder()
  {
    var stale = BareFolder("podre");
    var orphanExecutable = BareFolder("fora");

    Assert.Equal(
      orphanExecutable,
      HookEnvironment.Resolve(null, orphanExecutable, () => stale, orphanExecutable));
  }

  [Fact]
  public void HarnessVariableWithoutAiFolder_StillWinsOverCurrentDirectory()
  {
    var bare = BareFolder("sem-ai");
    var orphanExecutable = BareFolder("fora");

    Assert.Equal(bare, HookEnvironment.Resolve(bare, orphanExecutable, () => null, _temp));
  }

  [Fact]
  public void FallsBackToCurrentDirectory_WhenEverythingElseFails()
  {
    var orphanExecutable = BareFolder("fora");

    Assert.Equal(
      _temp,
      HookEnvironment.Resolve("   ", orphanExecutable, () => null, _temp));
  }

  [Fact]
  public void ResolutionSurvives_WhenTheWorkspaceReaderThrows()
  {
    var orphanExecutable = BareFolder("fora");

    Assert.Equal(
      _temp,
      HookEnvironment.Resolve(null, orphanExecutable, () => throw new IOException("disco"), _temp));
  }

  public void Dispose()
  {
    try { if (Directory.Exists(_temp)) Directory.Delete(_temp, recursive: true); }
    catch (Exception) { }
    GC.SuppressFinalize(this);
  }
}
