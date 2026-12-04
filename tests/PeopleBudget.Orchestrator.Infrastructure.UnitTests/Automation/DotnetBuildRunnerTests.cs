using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Infrastructure.Automation;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Automation;

// DotnetBuildRunner: cobrimos os 3 ramos de "Skip" (o caminho de execucao real do
// `dotnet build` spawna processo e nao e unit-testavel).
public class DotnetBuildRunnerTests
{
  private static DotnetBuildRunner Sut(ExecutionAutomationSettings settings)
    => new(Options.Create(settings));

  [Fact]
  public async Task RunAsync_WhenBuildDisabled_SkipsWithReason()
  {
    var sut = Sut(new ExecutionAutomationSettings { EnableBuild = false });

    var result = await sut.RunAsync(AutomationTestFixtures.Workspace(repositoryPath: AutomationTestFixtures.NewTempDir()));

    Assert.Equal("repository.build", result.ActionType);
    Assert.Equal("Skipped", result.Status);
    Assert.Contains("disabled", result.Output);
    Assert.Null(result.Error);
  }

  [Fact]
  public async Task RunAsync_WhenRepositoryPathMissing_Skips()
  {
    var sut = Sut(new ExecutionAutomationSettings { EnableBuild = true });

    var result = await sut.RunAsync(AutomationTestFixtures.Workspace(repositoryPath: string.Empty));

    Assert.Equal("Skipped", result.Status);
    Assert.Contains("not available", result.Output);
  }

  [Fact]
  public async Task RunAsync_WhenNoBuildTarget_Skips()
  {
    // Diretorio existe mas sem .sln nem .csproj buildavel -> Skip antes de spawnar.
    var repo = AutomationTestFixtures.NewTempDir();
    var sut = Sut(new ExecutionAutomationSettings { EnableBuild = true });

    var result = await sut.RunAsync(AutomationTestFixtures.Workspace(repositoryPath: repo));

    Assert.Equal("Skipped", result.Status);
    Assert.Contains("No .sln", result.Output);
  }
}
