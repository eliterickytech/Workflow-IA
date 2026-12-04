using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Infrastructure.Automation;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Automation;

// GitBranchWorkspaceMaterializer: cobrimos os ramos que nao spawnam git — os 2 Skip
// e o caso "worktree ja materializado" (repo/.git ja existe).
public class GitBranchWorkspaceMaterializerTests
{
  private static GitBranchWorkspaceMaterializer Sut(ExecutionAutomationSettings settings)
    => new(Options.Create(settings));

  [Fact]
  public async Task MaterializeAsync_WhenDisabled_Skips()
  {
    var sut = Sut(new ExecutionAutomationSettings { EnableGitBranch = false });

    var result = await sut.MaterializeAsync(AutomationTestFixtures.Workspace(
      sourceRepositoryPath: AutomationTestFixtures.NewTempDir()));

    Assert.Equal("repository.branch.materialize", result.ActionType);
    Assert.Equal("Skipped", result.Status);
    Assert.Contains("agente de implementacao prepara", result.Output);
    Assert.DoesNotContain("quem cria a branch da atividade e o agente Arquiteto", result.Output);
  }

  /// <summary>RIC-227: com a execucao rodando no proprio repositorio local (sem copia),
  /// origem e destino apontam para o mesmo lugar e nao ha worktree a materializar —
  /// tentar criar um ali destruiria o checkout do desenvolvedor.</summary>
  [Fact]
  public async Task MaterializeAsync_WhenRepositoryIsTheSourceItself_Skips()
  {
    var repo = AutomationTestFixtures.NewTempDir();
    var sut = Sut(new ExecutionAutomationSettings { EnableGitBranch = true });

    var result = await sut.MaterializeAsync(AutomationTestFixtures.Workspace(
      sourceRepositoryPath: repo,
      repositoryPath: repo));

    Assert.Equal("Skipped", result.Status);
    Assert.Contains("sem classificacao", result.Output);
  }

  [Fact]
  public async Task MaterializeAsync_WhenSourceMissing_Skips()
  {
    var sut = Sut(new ExecutionAutomationSettings { EnableGitBranch = true });

    var result = await sut.MaterializeAsync(AutomationTestFixtures.Workspace(sourceRepositoryPath: string.Empty));

    Assert.Equal("Skipped", result.Status);
    Assert.Contains("Source repository path is not available", result.Output);
  }

  [Fact]
  public async Task MaterializeAsync_WithAnotherDirectoryDoesNotAssumeAnUnclassifiedBranch()
  {
    var root = AutomationTestFixtures.NewTempDir();
    var source = AutomationTestFixtures.NewTempDir();
    var repo = Path.Combine(root, "repository");
    Directory.CreateDirectory(Path.Combine(repo, ".git"));

    var sut = Sut(new ExecutionAutomationSettings { EnableGitBranch = true });

    var result = await sut.MaterializeAsync(AutomationTestFixtures.Workspace(
      repositoryPath: repo, sourceRepositoryPath: source, root: root));

    Assert.Equal("Skipped", result.Status);
    Assert.Contains("Nenhum worktree foi criado", result.Output);
    Assert.Null(result.Error);
  }
}
