using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Guards;

/// <summary>
/// Regra: nao inserir `// DRHXXX-NNN` em codigo (memoria
/// no_inline_issue_id_comments: git blame + PR description ja resolvem).
/// HOOKS-3: so o trecho escrito neste turno (nao acusa legado).
/// PURA: (filePath, editedText) -> HookDecision.
/// </summary>
public static partial class InlineIssueIdRule
{
  private static readonly HashSet<string> CodeExts = new(StringComparer.OrdinalIgnoreCase)
  { ".cs", ".ts", ".tsx", ".js", ".jsx", ".py", ".java", ".go" };

  [GeneratedRegex(@"(?://|#|/\*)\s*(?:DRH[A-Z]+-\d+|TODO\(DRH[A-Z]+-\d+\)|FIX\(DRH[A-Z]+-\d+\))", RegexOptions.IgnoreCase)]
  private static partial Regex InlineIssueRegex();

  /// <summary>Fallback embutido do template warn-inline-issue.md.
  /// Vars: {{FILE_PATH}}, {{COUNT}}.</summary>
  public const string DefaultWarnTemplate =
    "[no_inline_issue_id] '{{FILE_PATH}}': o trecho escrito tem {{COUNT}} comentario(s) com ID de issue.\n" +
    "Convencao: nao escrever `// DRHXXX-NNN` em codigo (git blame + PR description ja resolvem).\n" +
    "Remova esses comentarios — o que precisa ser documentado vai na descricao do PR.";

  public static HookDecision Evaluate(string filePath, string editedText, string? warnTemplate = null)
  {
    if (!CodeExts.Contains(Path.GetExtension(filePath))) return HookDecision.Allow();
    if (string.IsNullOrEmpty(editedText)) return HookDecision.Allow();

    var matches = InlineIssueRegex().Matches(editedText);
    if (matches.Count == 0) return HookDecision.Allow();

    return HookDecision.Warn(TemplateText.Substitute(
      warnTemplate ?? DefaultWarnTemplate,
      ("FILE_PATH", filePath), ("COUNT", matches.Count.ToString())));
  }
}
