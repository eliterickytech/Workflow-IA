using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Guards;

/// <summary>
/// Regra: trecho recem-escrito em .md nao pode ter diacriticos (memoria
/// markdown_no_diacritics: Write corrompe multibyte; docs PT em ASCII).
/// HOOKS-3: analisa apenas o texto escrito NESTE turno, nao o arquivo inteiro.
/// O sample sai como codepoints U+XXXX (ASCII) — evita `??????` no console Windows.
/// PURA: (filePath, editedText) -> HookDecision.
/// </summary>
public static partial class AsciiMarkdownRule
{
  [GeneratedRegex(@"[À-ɏḀ-ỿ]")]
  private static partial Regex DiacriticRegex();

  /// <summary>Fallback embutido do template warn-diacritics.md.
  /// Vars: {{FILE_PATH}}, {{COUNT}}, {{SAMPLE}}.</summary>
  public const string DefaultWarnTemplate =
    "[ascii_markdown_guard] '{{FILE_PATH}}': o trecho escrito contem {{COUNT}} " +
    "diacriticos (ex.: {{SAMPLE}}).\n" +
    "Convencao do projeto: markdown em ASCII (Write tool corrompe multibyte).\n" +
    "Reescreva o trecho trocando acentos por equivalentes ASCII.";

  public static HookDecision Evaluate(string filePath, string editedText, string? warnTemplate = null)
  {
    if (!filePath.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) return HookDecision.Allow();
    if (string.IsNullOrEmpty(editedText)) return HookDecision.Allow();

    var matches = DiacriticRegex().Matches(editedText);
    if (matches.Count == 0) return HookDecision.Allow();

    var sample = string.Join(" ", matches
      .Select(m => m.Value[0])
      .Distinct()
      .Order()
      .Take(10)
      .Select(c => $"U+{(int)c:X4}"));

    return HookDecision.Warn(TemplateText.Substitute(
      warnTemplate ?? DefaultWarnTemplate,
      ("FILE_PATH", filePath), ("COUNT", matches.Count.ToString()), ("SAMPLE", sample)));
  }
}
