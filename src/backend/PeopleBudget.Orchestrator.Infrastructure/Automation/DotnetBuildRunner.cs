using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.Automation;

public class DotnetBuildRunner : IRepositoryBuildRunner
{
  private readonly ExecutionAutomationSettings _settings;

  public DotnetBuildRunner(IOptions<ExecutionAutomationSettings> settings)
  {
    _settings = settings.Value;
  }

  public async Task<RepositoryCommandResult> RunAsync(
    ExecutionWorkspaceInfo workspace,
    CancellationToken ct = default)
  {
    if (!_settings.EnableBuild)
      return Skip(workspace, "Build automation disabled by configuration.");

    if (string.IsNullOrWhiteSpace(workspace.RepositoryPath) || !Directory.Exists(workspace.RepositoryPath))
      return Skip(workspace, "Repository path is not available for build execution.");

    if (await NpmRepositoryCommandRunner.TryRunAsync(workspace, "build", TimeSpan.FromMinutes(Math.Max(1, _settings.BuildTimeoutMinutes)), ct) is { } npm)
      return npm;

    var targetPath = DotnetRepositoryCommandRunner.FindBuildTarget(workspace.RepositoryPath);
    if (string.IsNullOrWhiteSpace(targetPath))
      return Skip(workspace, "No .sln or buildable .csproj was found in the repository.");

    var commandArguments = $"build \"{targetPath}\" --nologo";
    var timeout = TimeSpan.FromMinutes(Math.Max(1, _settings.BuildTimeoutMinutes));

    return await DotnetRepositoryCommandRunner.RunAsync(
      "repository.build",
      workspace,
      commandArguments,
      targetPath,
      "build.log",
      timeout,
      ct);
  }

  private static RepositoryCommandResult Skip(ExecutionWorkspaceInfo workspace, string reason)
  {
    var now = DateTime.UtcNow;
    return new RepositoryCommandResult(
      "repository.build",
      string.IsNullOrWhiteSpace(workspace.RepositoryPath) ? workspace.RootPath : workspace.RepositoryPath,
      "Skipped",
      reason,
      null,
      now,
      now);
  }
}
