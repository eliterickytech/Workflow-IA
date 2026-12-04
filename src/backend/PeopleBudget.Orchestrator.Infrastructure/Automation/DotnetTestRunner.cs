using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.Automation;

public class DotnetTestRunner : IRepositoryTestRunner
{
  private readonly ExecutionAutomationSettings _settings;

  public DotnetTestRunner(IOptions<ExecutionAutomationSettings> settings)
  {
    _settings = settings.Value;
  }

  public async Task<RepositoryCommandResult> RunAsync(
    ExecutionWorkspaceInfo workspace,
    CancellationToken ct = default)
  {
    if (!_settings.EnableTests)
      return Skip(workspace, "Test automation disabled by configuration.");

    if (string.IsNullOrWhiteSpace(workspace.RepositoryPath) || !Directory.Exists(workspace.RepositoryPath))
      return Skip(workspace, "Repository path is not available for test execution.");

    if (await NpmRepositoryCommandRunner.TryRunAsync(workspace, "test", TimeSpan.FromMinutes(Math.Max(1, _settings.TestTimeoutMinutes)), ct) is { } npm)
      return npm;

    var targetPath = DotnetRepositoryCommandRunner.FindTestTarget(workspace.RepositoryPath);
    if (string.IsNullOrWhiteSpace(targetPath))
      return Skip(workspace, "No test solution or test project was found in the repository.");

    var resultsPath = Path.GetFullPath(Path.Combine(workspace.LogsPath, "tests-" + Guid.NewGuid().ToString("N")));
    var commandArguments = $"test \"{targetPath}\" --nologo --no-build --logger trx --results-directory \"{resultsPath}\"";
    var timeout = TimeSpan.FromMinutes(Math.Max(1, _settings.TestTimeoutMinutes));

    var result = await DotnetRepositoryCommandRunner.RunAsync(
      "repository.test",
      workspace,
      commandArguments,
      targetPath,
      "test.log",
      timeout,
      ct);
    if (result.Status != "Success") return result;
    var reports = Directory.Exists(resultsPath) ? Directory.GetFiles(resultsPath, "*.trx", SearchOption.AllDirectories) : [];
    var counters = reports.SelectMany(file => System.Xml.Linq.XDocument.Load(file).Descendants().Where(e => e.Name.LocalName == "Counters")).ToList();
    var executed = counters.Sum(c => int.TryParse(c.Attribute("executed")?.Value, out var count) ? count : 0);
    var failed = counters.Sum(c => int.TryParse(c.Attribute("failed")?.Value, out var count) ? count : 0);
    return executed > 0 && failed == 0 ? result : result with { Status = "Failed", Error = "Nenhum teste executado foi comprovado por TRX atual, ou ha falhas nos resultados." };
  }

  private static RepositoryCommandResult Skip(ExecutionWorkspaceInfo workspace, string reason)
  {
    var now = DateTime.UtcNow;
    return new RepositoryCommandResult(
      "repository.test",
      string.IsNullOrWhiteSpace(workspace.RepositoryPath) ? workspace.RootPath : workspace.RepositoryPath,
      "Skipped",
      reason,
      null,
      now,
      now);
  }
}
