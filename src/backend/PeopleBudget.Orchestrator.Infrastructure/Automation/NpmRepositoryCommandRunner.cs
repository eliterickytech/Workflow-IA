using System.Text.Json;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.Infrastructure.Automation;

internal static class NpmRepositoryCommandRunner
{
  public static async Task<RepositoryCommandResult?> TryRunAsync(ExecutionWorkspaceInfo workspace, string script,
    TimeSpan timeout, CancellationToken ct)
  {
    var manifest = Path.Combine(workspace.RepositoryPath, "package.json");
    if (!File.Exists(manifest)) return null;
    using var json = JsonDocument.Parse(await File.ReadAllTextAsync(manifest, ct));
    if (!json.RootElement.TryGetProperty("scripts", out var scripts) || !scripts.TryGetProperty(script, out var command))
      return new RepositoryCommandResult("repository." + script, manifest, "Failed", null,
        $"package.json sem script {script}; nao ha validacao executavel cadastrada no repositorio.", DateTime.UtcNow, DateTime.UtcNow);
    var text = command.GetString() ?? "";
    var args = "run " + script;
    if (script == "test")
    {
      if (text.Contains("ng test", StringComparison.Ordinal)) args += " -- --watch=false";
      else if (text.Contains("vitest", StringComparison.Ordinal) && !text.Contains("run", StringComparison.Ordinal)) args += " -- --run";
    }
    return await DotnetRepositoryCommandRunner.RunAsync("repository." + script, workspace, args, manifest, script + ".log", timeout, ct, "npm");
  }
}
