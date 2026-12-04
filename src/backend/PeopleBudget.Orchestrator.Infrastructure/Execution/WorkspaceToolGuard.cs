using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Infrastructure.Cli;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;
using PeopleBudget.Orchestrator.Shared.Auth;
using PeopleBudget.Orchestrator.Shared.Git;
using PeopleBudget.Orchestrator.Shared.Hooks;

namespace PeopleBudget.Orchestrator.Infrastructure.Execution;

public sealed class WorkspaceToolGuard(IOptions<ApprovalLaunchOptions> options, CliApprovalLaunch approval) : IWorkspaceToolGuard
{
  public async Task<string?> EnsureAllowedAsync(WorkspaceToolContext context, WorkspaceToolCall call, string path, string eventName, CancellationToken ct)
  {
    var root = context.Workspace.KnowledgeBasePath;
    var hook = options.Value.HooksExecutablePath;
    if (string.IsNullOrWhiteSpace(hook))
      hook = Path.Combine(root, ".ai", "hooks", "bin", "ma-hooks.dll");
    if (string.IsNullOrWhiteSpace(root) || !File.Exists(hook))
      throw new InvalidOperationException("Hooks de protecao indisponiveis no workspace. Sincronize o ambiente antes de executar alteracoes por API.");

    var input = call.Operation == "run"
      ? (object)new { command = call.Command }
      : new { file_path = path, content = call.Content ?? "" };
    var payload = JsonSerializer.Serialize(new
    {
      tool_name = call.Operation == "run" ? "Bash" : "Write", tool_input = input,
      session_id = context.ExecutionId?.ToString(), cwd = context.Workspace.RepositoryPath, hook_event_name = eventName
    });
    var events = eventName == "PreToolUse" && options.Value.InjectToolGate
      ? new[] { eventName, "tool_approval_gate" } : new[] { eventName };
    var notices = new List<string>();
    foreach (var hookEvent in events)
    {
      var process = new ProcessStartInfo("dotnet")
      {
        WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true,
        UseShellExecute = false, CreateNoWindow = true
      };
      process.ArgumentList.Add(hook);
      process.ArgumentList.Add(hookEvent);
      process.Environment["CLAUDE_PROJECT_DIR"] = root;
      if (context.ExecutionId is { } executionId)
        process.Environment[CliExecutionRole.ExecutionEnvVar] = executionId.ToString();
      foreach (var pair in new CliExecutionRole(context.AgentName, WorkingBranchName.IssueKeyOf(context.Activity)).ToEnvironment())
        process.Environment[pair.Key] = pair.Value;
      if (context.UserId is { } owner)
        process.Environment[UserSessionFile.SessionUserEnvVar] = owner.Value.ToString();
      foreach (var pair in approval.EnvironmentFor("api")) process.Environment[pair.Key] = pair.Value;
      var notice = await WorkspaceToolRunner.RunAsync(process, TimeSpan.FromMilliseconds(Math.Max(1000, options.Value.HookTimeoutMs)), ct, payload);
      if (!string.IsNullOrWhiteSpace(notice)) notices.Add(notice);
    }
    return notices.Count == 0 ? null : string.Join("\n", notices);
  }
}
