using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Scope;

/// <summary>
/// Escopo de arquivos declarado nos docs do workflow (spec/plan/tasks) —
/// compartilhado por file_scope_guard e prettier_pollution_detector.
/// PURO: extracao de paths de markdown + matching (HOOKS-1: nunca casa por
/// nome de arquivo isolado, exige >= 2 segmentos de path).
/// </summary>
public static partial class ScopeMatcher
{
  public static readonly string[] ScopeDocNames = ["tecnico.md", "spec.md", "plan.md", "tasks.md", "progress.md"];

  [GeneratedRegex(@"`([^`\n]{3,200}\.[a-zA-Z0-9]{1,8})`")]
  private static partial Regex CodeSpanRegex();

  [GeneratedRegex(@"\[([^\]]+)\]\(([^)]+)\)")]
  private static partial Regex MarkdownLinkRegex();

  /// <summary>Extrai caminhos citados em markdown (`code` ou [link](path)).
  /// Normaliza: remove `./`/`../` iniciais, troca `\` por `/`.</summary>
  public static HashSet<string> ExtractReferencedPaths(string text)
  {
    var raw = new List<string>();
    foreach (Match m in CodeSpanRegex().Matches(text)) raw.Add(m.Groups[1].Value);
    foreach (Match m in MarkdownLinkRegex().Matches(text)) raw.Add(m.Groups[2].Value);

    var paths = new HashSet<string>(StringComparer.Ordinal);
    foreach (var p in raw)
    {
      if (!p.Contains('.')) continue;
      var norm = p.Trim().TrimStart('.', '/').Replace('\\', '/');
      if (norm.Length > 0) paths.Add(norm);
    }
    return paths;
  }

  /// <summary>True se algum candidato casa uma entrada do escopo.
  /// Regra anti-falso-positivo (HOOKS-1): so casa entradas com >= 2 segmentos
  /// (`pasta/arquivo.ext`); nome isolado NUNCA libera. Igualdade exata ou
  /// sufixo de path (`.../pasta/arquivo.ext`).</summary>
  public static bool IsMatch(IReadOnlyList<string> candidates, IReadOnlySet<string> scope)
  {
    foreach (var s in scope)
    {
      if (!s.Contains('/')) continue;
      foreach (var r in candidates)
      {
        if (!string.IsNullOrEmpty(r) && (r == s || r.EndsWith("/" + s, StringComparison.Ordinal)))
          return true;
      }
    }
    return false;
  }
}
