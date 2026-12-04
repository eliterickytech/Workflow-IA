using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Infrastructure.Automation;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Automation;

// ApplyPatchImplementationRunner aplica patches (formato apply_patch) sobre um repo
// no filesystem. Totalmente unit-testavel com diretorio temporario: cobre os Skips,
// Add/Update/Delete e o ramo de falha (update em arquivo inexistente).
public class ApplyPatchImplementationRunnerTests
{
  private static ApplyPatchImplementationRunner Sut(bool enable = true)
    => new(Options.Create(new ExecutionAutomationSettings { EnableImplementation = enable }));

  private static ExecutionWorkspaceInfo RepoWorkspace(out string repo)
  {
    repo = AutomationTestFixtures.NewTempDir();
    return AutomationTestFixtures.Workspace(repositoryPath: repo);
  }

  [Fact]
  public async Task RunAsync_WhenDisabled_Skips()
  {
    var ws = RepoWorkspace(out _);

    var result = await Sut(enable: false).RunAsync(ws, "*** Begin Patch\n*** End Patch");

    Assert.Equal("Skipped", result.Status);
    Assert.Contains("disabled", result.Output);
  }

  [Fact]
  public async Task RunAsync_WhenRepositoryMissing_Skips()
  {
    var ws = AutomationTestFixtures.Workspace(repositoryPath: string.Empty);

    var result = await Sut().RunAsync(ws, "anything");

    Assert.Equal("Skipped", result.Status);
    Assert.Contains("not available", result.Output);
  }

  [Fact]
  public async Task RunAsync_WhenOutputEmpty_Skips()
  {
    var ws = RepoWorkspace(out _);

    var result = await Sut().RunAsync(ws, "   ");

    Assert.Equal("Skipped", result.Status);
    Assert.Contains("empty", result.Output);
  }

  [Fact]
  public async Task RunAsync_WhenNoRepositoryChangesMarker_Skips()
  {
    var ws = RepoWorkspace(out _);

    var result = await Sut().RunAsync(ws, "Analisei tudo. NO_REPOSITORY_CHANGES necessarias.");

    Assert.Equal("Skipped", result.Status);
    Assert.Contains("no repository changes", result.Output);
  }

  [Fact]
  public async Task RunAsync_WhenNoPatchBlock_Skips()
  {
    var ws = RepoWorkspace(out _);

    var result = await Sut().RunAsync(ws, "Texto sem bloco de patch.");

    Assert.Equal("Skipped", result.Status);
    Assert.Contains("No apply_patch block", result.Output);
  }

  [Fact]
  public async Task RunAsync_AddFile_CreatesFileAndReturnsSuccess()
  {
    var ws = RepoWorkspace(out var repo);
    var patch = "*** Begin Patch\n*** Add File: created.txt\n+hello\n+world\n*** End Patch";

    var result = await Sut().RunAsync(ws, patch);

    Assert.Equal("Success", result.Status);
    Assert.Contains("Applied 1 patch operation", result.Output);
    var created = Path.Combine(repo, "created.txt");
    Assert.True(File.Exists(created));
    Assert.Equal("hello\nworld", File.ReadAllText(created));
  }

  [Fact]
  public async Task RunAsync_UpdateFile_AppliesHunk()
  {
    var ws = RepoWorkspace(out var repo);
    File.WriteAllText(Path.Combine(repo, "data.txt"), "alpha\nbeta\ngamma");
    var patch = "*** Begin Patch\n*** Update File: data.txt\n@@\n alpha\n-beta\n+BETA\n gamma\n*** End Patch";

    var result = await Sut().RunAsync(ws, patch);

    Assert.Equal("Success", result.Status);
    var content = File.ReadAllText(Path.Combine(repo, "data.txt"));
    Assert.Contains("BETA", content);
    Assert.DoesNotContain("beta", content);
  }

  [Fact]
  public async Task RunAsync_DeleteFile_RemovesFile()
  {
    var ws = RepoWorkspace(out var repo);
    var target = Path.Combine(repo, "gone.txt");
    File.WriteAllText(target, "bye");
    var patch = "*** Begin Patch\n*** Delete File: gone.txt\n*** End Patch";

    var result = await Sut().RunAsync(ws, patch);

    Assert.Equal("Success", result.Status);
    Assert.False(File.Exists(target));
  }

  [Fact]
  public async Task RunAsync_UpdateMissingFile_ReturnsFailed()
  {
    var ws = RepoWorkspace(out _);
    var patch = "*** Begin Patch\n*** Update File: missing.txt\n@@\n x\n-y\n+z\n*** End Patch";

    var result = await Sut().RunAsync(ws, patch);

    Assert.Equal("Failed", result.Status);
    Assert.Contains("Cannot update missing file", result.Error);
  }
}
