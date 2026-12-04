using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Infrastructure.Automation;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Automation;

// DotnetTestRunner: cobrimos os 3 ramos de "Skip"; a execucao real do `dotnet test`
// spawna processo e nao e unit-testavel.
public class DotnetTestRunnerTests
{
  private static DotnetTestRunner Sut(ExecutionAutomationSettings settings)
    => new(Options.Create(settings));

  [Fact]
  public async Task RunAsync_WhenTestsDisabled_SkipsWithReason()
  {
    var sut = Sut(new ExecutionAutomationSettings { EnableTests = false });

    var result = await sut.RunAsync(AutomationTestFixtures.Workspace(repositoryPath: AutomationTestFixtures.NewTempDir()));

    Assert.Equal("repository.test", result.ActionType);
    Assert.Equal("Skipped", result.Status);
    Assert.Contains("disabled", result.Output);
  }

  [Fact]
  public async Task RunAsync_WhenRepositoryPathMissing_Skips()
  {
    var sut = Sut(new ExecutionAutomationSettings { EnableTests = true });

    var result = await sut.RunAsync(AutomationTestFixtures.Workspace(repositoryPath: string.Empty));

    Assert.Equal("Skipped", result.Status);
    Assert.Contains("not available", result.Output);
  }

  [Fact]
  public async Task RunAsync_WhenNoTestTarget_Skips()
  {
    // Diretorio existe mas sem projeto de teste (*.csproj com "Test") -> Skip.
    var repo = AutomationTestFixtures.NewTempDir();
    File.WriteAllText(Path.Combine(repo, "App.csproj"), "<Project />");
    var sut = Sut(new ExecutionAutomationSettings { EnableTests = true });

    var result = await sut.RunAsync(AutomationTestFixtures.Workspace(repositoryPath: repo));

    Assert.Equal("Skipped", result.Status);
    Assert.Contains("No test", result.Output);
  }
}
