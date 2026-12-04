using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>
/// SubagentStop — injeta `git diff --stat` no contexto antes do gate.
/// Memoria subagent_report_verify_with_git_diff: relatorio do subagente e
/// intencao, nao verdade — o diff real obriga validacao.
/// HOOKS-3: usa o cwd do subagente (repo onde ele trabalhou).
/// </summary>
public sealed class VerifyWithGitDiffHook(
  IExecutionState state, IGitClient git, IWorkspace workspace, IMessageTemplates templates) : IHook
{
  public string Name => "verify_with_git_diff";

  public HookDecision Execute(HookPayload payload)
  {
    var issue = state.ActiveIssue;
    if (string.IsNullOrWhiteSpace(issue)) return HookDecision.Allow();

    var cwd = payload.Cwd ?? workspace.ProjectRoot;
    var repo = git.FindRepoRoot(cwd) ?? cwd;

    var stat = git.DiffStat(repo);
    if (string.IsNullOrWhiteSpace(stat)) return HookDecision.Allow();

    var repoName = Path.GetFileName(repo.TrimEnd('\\', '/'));
    return HookDecision.Context(TemplateText.Substitute(
      templates.Load(Name, "context-diff"),
      ("ISSUE", issue), ("REPO_NAME", repoName), ("DIFF", stat)),
      eventName: "SubagentStop");
  }
}
