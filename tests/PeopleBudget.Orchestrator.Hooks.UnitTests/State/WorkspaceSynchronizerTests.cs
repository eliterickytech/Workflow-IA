using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;
using Xunit;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.State;

/// <summary>
/// RIC-219. O que precisa ficar provado: um caminho podre NUNCA e aceito, porque um
/// hook apontado para o repositorio errado bloqueia (ou libera) em silencio com o
/// catalogo de outro projeto — falha muito pior que "nao sei onde e".
/// </summary>
public class WorkspaceSynchronizerTests : IDisposable
{
  private readonly string _temp = Path.Combine(Path.GetTempPath(), $"pb-ws-{Guid.NewGuid():N}");

  private string RepoWithAiFolder()
  {
    Directory.CreateDirectory(Path.Combine(_temp, "repo", ".ai"));
    return Path.Combine(_temp, "repo");
  }

  [Fact]
  public void IsUsable_IsFalse_WhenPathDoesNotExist()
    => Assert.False(WorkspaceFile.IsUsable(Path.Combine(_temp, "nao-existe")));

  [Fact]
  public void IsUsable_IsFalse_WhenPathExistsButHasNoAiFolder()
  {
    var bare = Path.Combine(_temp, "sem-ai");
    Directory.CreateDirectory(bare);
    Assert.False(WorkspaceFile.IsUsable(bare));
  }

  [Fact]
  public void IsUsable_IsTrue_WhenPathHasAiFolder()
    => Assert.True(WorkspaceFile.IsUsable(RepoWithAiFolder()));

  [Fact]
  public void IsUsable_IsFalse_WhenPathIsNullOrBlank()
  {
    Assert.False(WorkspaceFile.IsUsable(null));
    Assert.False(WorkspaceFile.IsUsable("   "));
  }

  [Fact]
  public void Run_DoesNotFail_WhenApiIsUnavailable()
    => Assert.Equal(0, WorkspaceSynchronizer.Run(new StubApi(null), () => "now"));

  [Fact]
  public void Run_DoesNotFail_WhenUserHasNoRegisteredPath()
    => Assert.Equal(0, WorkspaceSynchronizer.Run(
        new StubApi(new WorkspaceInfo("p", "Projeto", "s", "Sub", null)), () => "now"));

  [Fact]
  public void Run_DoesNotFail_WhenRegisteredPathIsStale()
    => Assert.Equal(0, WorkspaceSynchronizer.Run(
        new StubApi(new WorkspaceInfo("p", "Projeto", "s", "Sub", Path.Combine(_temp, "sumiu"))),
        () => "now"));

  public void Dispose()
  {
    try { if (Directory.Exists(_temp)) Directory.Delete(_temp, recursive: true); }
    catch (Exception) { }
    GC.SuppressFinalize(this);
  }

  private sealed class StubApi(WorkspaceInfo? workspace) : IOrchestratorApi
  {
    public WorkspaceInfo? GetMyWorkspace() => workspace;
    public ExecutionSnapshot? GetExecution(string executionId) => null;
    public IReadOnlyList<AgentOutputSpec>? GetAgentOutputs(string agentId, string? workflowVariant) => null;

    public AgentOutputsFailure LastAgentOutputsFailure => AgentOutputsFailure.None;
    public IReadOnlyList<WorkflowGateInfo>? GetWorkflowGates(string workflowName) => null;
    public WorkflowCatalogResult GetWorkflowCatalog() => WorkflowCatalogResult.Ok([]);

    public SessionContextResult GetSessionContext()
      => SessionContextResult.Failed(ESessionContextFailure.MissingToken);
  }
}
