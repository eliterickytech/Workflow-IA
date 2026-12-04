using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Hooks.Domain.Shell;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Guards;

/// <summary>
/// Regra: `git commit` sem -n / --no-verify e bloqueado.
///
/// Memoria commit_always_no_verify: todo commit nos repos do ecossistema usa -n
/// para pular pre-commit/pretty-quick.
///
/// HOOKS-3 (precisao): o comando e quebrado em segmentos respeitando aspas, e so
/// validamos o segmento cujo PRIMEIRO token e `git` com subcomando `commit`.
/// Assim `echo "git commit"` nao bloqueia. O -n/--no-verify e procurado apenas em
/// tokens FORA de aspas — `git commit -m "usar -n aqui"` continua sendo bloqueado.
///
/// PURA: string -> HookDecision. Sem IO — unit-testavel direto.
/// </summary>
public static partial class CommitNoVerifyRule
{
  private static readonly HashSet<string> GlobalValueOpts = new(StringComparer.Ordinal)
  { "-c", "-C", "--git-dir", "--work-tree", "--namespace", "--exec-path", "--config-env" };

  [GeneratedRegex(@"^-[a-zA-Z]+$")]
  private static partial Regex ShortFlagRegex();

  /// <summary>Fallback embutido do template block.md (guardrail nunca fica mudo).</summary>
  public const string DefaultBlockTemplate =
    "[commit_no_verify_enforcer] Bloqueado: `git commit` sem -n / --no-verify.\n" +
    "Convencao do projeto ativo: SEMPRE commitar com -n (pre-commit/pretty-quick\n" +
    "polui o diff). Re-execute com `git commit -n -m \"...\"`.";

  public static HookDecision Evaluate(string command, string? blockTemplate = null)
  {
    if (string.IsNullOrWhiteSpace(command)) return HookDecision.Allow();

    foreach (var segment in ShellCommandParser.SplitSegments(command))
    {
      var tokens = ShellCommandParser.Tokenize(segment);
      if (IsGitCommit(tokens) && !HasNoVerify(tokens))
        return HookDecision.Block(blockTemplate ?? DefaultBlockTemplate);
    }
    return HookDecision.Allow();
  }

  internal static bool IsGitCommit(List<string> tokens)
  {
    if (tokens.Count == 0) return false;
    var exe = Path.GetFileName(tokens[0]).ToLowerInvariant();
    if (exe is not ("git" or "git.exe")) return false;

    var i = 1;
    while (i < tokens.Count)
    {
      var t = tokens[i];
      if (GlobalValueOpts.Contains(t)) { i += 2; continue; }
      if (t.StartsWith('-')) { i++; continue; }
      return t == "commit";
    }
    return false;
  }

  internal static bool HasNoVerify(List<string> tokens)
  {
    foreach (var t in tokens)
    {
      if (t == "--no-verify") return true;
      if (ShortFlagRegex().IsMatch(t) && t.AsSpan(1).Contains('n'))
        return true;
    }
    return false;
  }
}
