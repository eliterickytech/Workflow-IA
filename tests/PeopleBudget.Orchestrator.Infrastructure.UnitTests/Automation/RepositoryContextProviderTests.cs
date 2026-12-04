using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Infrastructure.Automation;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Automation;

/// <summary>
/// RepositoryContextProvider varre o repo e ranqueia arquivos por relevancia. Desde a Frente 14
/// (RIC-227) devolve CAMINHOS, nunca conteudo — o que precisa ficar provado aqui e que nenhum
/// texto de arquivo volta a vazar para o prompt, porque era essa a maior fatia do envelope.
/// </summary>
public class RepositoryContextProviderTests
{
  [Fact]
  public async Task BuildContextAsync_SearchesContentAndSeesUncommittedChangesWithoutLeakingContent()
  {
    var repo = AutomationTestFixtures.NewTempDir();
    var path = Path.Combine(repo, "Opaque.cs");
    File.WriteAllText(path, "public class Opaque { public void CalculateForecast() {} }");
    var ws = AutomationTestFixtures.Workspace(repositoryPath: repo);
    Assert.Equal("- Opaque.cs", await Sut().BuildContextAsync(ws, "forecast", Array.Empty<string>()));
    File.WriteAllText(path, "public class Opaque { public void CalculateSalary() {} }");
    Assert.Empty(await Sut().BuildContextAsync(ws, "forecast", Array.Empty<string>()));
    Assert.Equal("- Opaque.cs", await Sut().BuildContextAsync(ws, "salary", Array.Empty<string>()));
  }
  private static RepositoryContextProvider Sut(ExecutionAutomationSettings? settings = null)
    => new(
      Options.Create(settings ?? new ExecutionAutomationSettings()),
      Substitute.For<ILogger<RepositoryContextProvider>>());

  [Fact]
  public async Task BuildContextAsync_WhenRepositoryPathMissing_ReturnsEmpty()
  {
    var ws = AutomationTestFixtures.Workspace(repositoryPath: string.Empty);

    var context = await Sut().BuildContextAsync(ws, "Budget report", new[] { "orcamento" });

    Assert.Equal(string.Empty, context);
  }

  [Fact]
  public async Task BuildContextAsync_WhenNoKeywords_ReturnsEmpty()
  {
    var repo = AutomationTestFixtures.NewTempDir();
    File.WriteAllText(Path.Combine(repo, "Foo.cs"), "class Foo {}");
    var ws = AutomationTestFixtures.Workspace(repositoryPath: repo);

    var context = await Sut().BuildContextAsync(ws, "a b", Array.Empty<string>());

    Assert.Equal(string.Empty, context);
  }

  [Fact]
  public async Task BuildContextAsync_WhenMatchingFile_ListsRelativePath()
  {
    var repo = AutomationTestFixtures.NewTempDir();
    File.WriteAllText(Path.Combine(repo, "BudgetService.cs"), "public class BudgetService { }");
    var ws = AutomationTestFixtures.Workspace(repositoryPath: repo);

    var context = await Sut().BuildContextAsync(ws, "Budget report", new[] { "orcamento" });

    Assert.Equal("- BudgetService.cs", context);
  }

  [Fact]
  public async Task BuildContextAsync_NeverLeaksFileContent()
  {
    var repo = AutomationTestFixtures.NewTempDir();
    File.WriteAllText(Path.Combine(repo, "BudgetService.cs"), "SEGREDO_DO_ARQUIVO");
    var ws = AutomationTestFixtures.Workspace(repositoryPath: repo);

    var context = await Sut().BuildContextAsync(ws, "Budget report", new[] { "orcamento" });

    Assert.DoesNotContain("SEGREDO_DO_ARQUIVO", context);
    Assert.DoesNotContain("--- FILE:", context);
  }

  [Fact]
  public async Task BuildContextAsync_LimitsIndexToConfiguredSize()
  {
    var repo = AutomationTestFixtures.NewTempDir();
    for (var index = 0; index < 5; index++)
      File.WriteAllText(Path.Combine(repo, $"BudgetService{index}.cs"), "class X { }");
    var ws = AutomationTestFixtures.Workspace(repositoryPath: repo);
    var settings = new ExecutionAutomationSettings { MaxRepositoryContextFiles = 2 };

    var context = await Sut(settings).BuildContextAsync(ws, "Budget report", new[] { "orcamento" });

    Assert.Equal(2, context.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
  }
}
