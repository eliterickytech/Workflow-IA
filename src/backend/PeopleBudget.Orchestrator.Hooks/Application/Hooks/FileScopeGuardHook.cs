using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Services;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Scope;
using PeopleBudget.Orchestrator.Hooks.Domain.Shell;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>
/// PreToolUse:Edit|Write|MultiEdit|Bash — bloqueia edits fora do escopo da ISSUE ativa
/// (memoria file_scope_hard_rule).
/// - Sem execucao ativa: passa (modo livre).
/// - Com execucao: arquivo deve estar citado em data/{slug}/out/{ISSUE}/spec|plan|tasks|progress.
///   Repos irmaos sao resolvidos subindo ate .git; matching nos dois formatos
///   (repo-relativo e prefixado com o nome do repo), exigindo >= 2 segmentos.
/// - Excecoes: data/{slug}/out/{ISSUE}/** e arquivos de memoria do harness.
///
/// <para>O <c>Bash</c> entrou na cobertura na RIC-254: enquanto o guard so via
/// <c>Write</c>/<c>Edit</c>, bloquear a escrita nao impedia nada — bastava gravar o mesmo
/// arquivo com <c>cat &gt; arquivo</c>. Os alvos de escrita da linha saem do
/// <see cref="ShellWriteTargets"/>; leitura passa livre.</para>
/// </summary>
public sealed class FileScopeGuardHook(
  IExecutionState state, IWorkspace workspace, IGitClient git, IMessageTemplates templates) : IHook
{

  public string Name => "file_scope_guard";

  public HookDecision Execute(HookPayload payload)
  {
    if (!state.HasActiveExecution) return HookDecision.Allow();
    var issue = state.ActiveIssue;
    if (string.IsNullOrWhiteSpace(issue)) return HookDecision.Allow();

    var written = WrittenPaths(payload);
    if (written.Count == 0) return HookDecision.Allow();

    var scope = new ScopeDocs(workspace).Collect(issue);
    if (scope.Count == 0) return HookDecision.Allow();

    var offender = written.FirstOrDefault(path => !IsInScope(path, issue, scope));
    if (offender is null) return HookDecision.Allow();

    return HookDecision.Block(TemplateText.Substitute(
      templates.Load(Name, "block-out-of-scope"),
      ("FILE_PATH", offender), ("ISSUE", issue), ("OUT_DIR", $"data/{workspace.Slug}/out")));
  }

  /// <summary>
  /// Arquivos que ESTA chamada grava: o alvo da ferramenta de edicao, ou os alvos de
  /// escrita extraidos da linha quando a ferramenta e shell. Vazio significa "so leitura",
  /// e leitura nunca e bloqueada.
  /// </summary>
  private static List<string> WrittenPaths(HookPayload payload)
  {
    if (!string.IsNullOrWhiteSpace(payload.FilePath)) return [payload.FilePath];
    return [.. ShellWriteTargets.Extract(payload.Command)];
  }

  private bool IsInScope(string filePath, string issue, IReadOnlySet<string> scope)
  {
    var (candidates, relProject) = PathCandidates(filePath);

    if (relProject is not null)
    {
      if (relProject.StartsWith("data/", StringComparison.Ordinal)
          && relProject.Contains($"/out/{issue}/", StringComparison.Ordinal)) return true;
      if (relProject.Contains("/memory/", StringComparison.Ordinal)
          || relProject.StartsWith("memory/", StringComparison.Ordinal)) return true;
    }

    if (candidates.Count == 0) return true;

    return ScopeMatcher.IsMatch(candidates, scope);
  }

  /// <summary>Candidatos de path para matching + rel ao project root (ou null).</summary>
  private (List<string> Candidates, string? RelProject) PathCandidates(string filePath)
  {
    string resolved;
    try { resolved = Path.GetFullPath(filePath); }
    catch (Exception) { return ([], null); }

    var root = Path.GetFullPath(workspace.ProjectRoot);
    var relToRoot = Path.GetRelativePath(root, resolved).Replace('\\', '/');
    if (!relToRoot.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(relToRoot))
      return ([relToRoot], relToRoot);

    var repo = git.FindRepoRoot(resolved);
    if (repo is null) return ([], null);

    var relToRepo = Path.GetRelativePath(repo, resolved).Replace('\\', '/');
    if (relToRepo.StartsWith("..", StringComparison.Ordinal)) return ([], null);

    var repoName = Path.GetFileName(repo.TrimEnd('\\', '/'));
    return ([relToRepo, $"{repoName}/{relToRepo}"], null);
  }
}
