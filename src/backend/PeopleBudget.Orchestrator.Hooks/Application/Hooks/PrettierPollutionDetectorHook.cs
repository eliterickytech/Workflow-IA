using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Services;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Scope;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>
/// PostToolUse:Bash — apos `git merge origin/dev`, avisa sobre arquivos fora do
/// escopo (memoria merge_prettier_pollution: pretty-quick reformata fora do escopo).
/// HOOKS-1: o merge acontece no REPO IRMAO — usa o cwd do payload como repo do
/// diff, e so diffa se origin/dev existir naquele repo.
/// </summary>
public sealed partial class PrettierPollutionDetectorHook(
  IExecutionState state, IWorkspace workspace, IGitClient git, IMessageTemplates templates) : IHook
{

  [GeneratedRegex(@"\bgit\s+merge\s+(?:origin/)?dev\b|\bgit\s+pull\s+origin\s+dev\b")]
  private static partial Regex MergeRegex();

  private static readonly string[] ScopeDocNames = ["tecnico.md", "spec.md", "plan.md", "tasks.md"];

  public string Name => "prettier_pollution_detector";

  public HookDecision Execute(HookPayload payload)
  {
    var cmd = payload.Command ?? string.Empty;
    if (cmd.Length == 0 || !MergeRegex().IsMatch(cmd)) return HookDecision.Allow();

    var issue = state.ActiveIssue;
    if (string.IsNullOrWhiteSpace(issue)) return HookDecision.Allow();

    var cwd = payload.Cwd ?? workspace.ProjectRoot;
    var repo = git.FindRepoRoot(cwd) ?? cwd;

    if (!git.RefExists(repo, "origin/dev"))
      return HookDecision.Allow();

    var changed = git.DiffNameOnly(repo, "origin/dev");
    if (changed.Count == 0) return HookDecision.Allow();

    var scope = new ScopeDocs(workspace).Collect(issue, ScopeDocNames);
    if (scope.Count == 0) return HookDecision.Allow();

    var repoName = Path.GetFileName(repo.TrimEnd('\\', '/'));
    var suspicious = changed
      .Where(f => !ScopeMatcher.IsMatch([f, $"{repoName}/{f}"], scope)
               && !(f.StartsWith("data/", StringComparison.Ordinal)
                    && f.Contains($"/out/{issue}/", StringComparison.Ordinal)))
      .ToList();
    if (suspicious.Count == 0) return HookDecision.Allow();

    var sample = string.Join("\n  ", suspicious.Take(10));
    return HookDecision.Warn(TemplateText.Substitute(
      templates.Load(Name, "warn-pollution"),
      ("REPO_NAME", repoName), ("COUNT", suspicious.Count.ToString()),
      ("ISSUE", issue), ("SAMPLE", sample), ("OUT_DIR", $"data/{workspace.Slug}/out")));
  }
}
