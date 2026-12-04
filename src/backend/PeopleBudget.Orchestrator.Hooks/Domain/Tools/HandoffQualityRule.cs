using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Tools;

/// <summary>
/// Regra pura da validacao de handoff entre agentes (porta do
/// <c>handoff_quality.py</c>): 6 blocos obrigatorios, tamanho minimo, bullets em
/// "Decisoes tomadas" e itens em "Artefatos produzidos".
/// </summary>
public static class HandoffQualityRule
{
  private static readonly string[] RequiredBlocks =
  [
    "Resumo executivo",
    "Decisoes tomadas",
    "Artefatos produzidos",
    "Restricoes e premissas",
    "Pontos em aberto",
    "O que o proximo agente DEVE entregar",
  ];

  private const int MinCharsTotal = 400;
  private const int MinCharsPerBlock = 30;

  public static ValidationResult Evaluate(string text)
  {
    var result = new ValidationResult();

    var stripped = text.Trim();
    if (stripped.Length < MinCharsTotal)
    {
      result.Line($"[FAIL] tamanho total {stripped.Length} chars (minimo {MinCharsTotal})");
      result.MarkFailed();
    }
    else
    {
      result.Line($"[OK  ] tamanho total: {stripped.Length} chars");
    }

    var head = text.Length <= 200 ? text : text[..200];
    if (Regex.IsMatch(head, "Handoff", RegexOptions.IgnoreCase))
      result.Line("[OK  ] cabecalho menciona 'Handoff'");
    else
    {
      result.Line("[WARN] cabecalho nao parece de handoff");
      result.MarkWarned();
    }

    var blocks = SplitBlocks(text);
    result.Line("");
    result.Line("  Blocos obrigatorios:");
    foreach (var required in RequiredBlocks)
    {
      var body = FindBlock(blocks, required);
      if (body is null)
      {
        result.Line($"    [FAIL] '{required}' ausente");
        result.MarkFailed();
      }
      else if (body.Length < MinCharsPerBlock)
      {
        result.Line($"    [FAIL] '{required}' presente mas vazio ({body.Length} chars; minimo {MinCharsPerBlock})");
        result.MarkFailed();
      }
      else
      {
        result.Line($"    [OK  ] '{required}' ({body.Length} chars)");
      }
    }

    var decisoes = FindBlock(blocks, "Decisoes tomadas");
    if (decisoes is not null)
    {
      var bullets = Regex.Matches(decisoes, @"^\s*-\s+", RegexOptions.Multiline).Count;
      if (bullets < 1)
      {
        result.Line($"  [FAIL] 'Decisoes tomadas' sem bullets (encontrei {bullets})");
        result.MarkFailed();
      }
      else
      {
        result.Line($"  [OK  ] 'Decisoes tomadas' tem {bullets} bullets");
      }
    }

    var artefatos = FindBlock(blocks, "Artefatos produzidos");
    if (artefatos is not null)
    {
      var rows = Regex.Matches(artefatos, @"^\|.+\|", RegexOptions.Multiline)
        .Select(m => m.Value)
        .Where(r => !Regex.IsMatch(r, @"^\|\s*-+\s*\|"))
        .Count();
      var bullets = Regex.Matches(artefatos, @"^\s*-\s+", RegexOptions.Multiline).Count;
      var totalItems = rows - 1 + bullets;
      if (totalItems < 1)
      {
        result.Line("  [FAIL] 'Artefatos produzidos' sem itens (tabela vazia ou bullets vazios)");
        result.MarkFailed();
      }
      else
      {
        result.Line($"  [OK  ] 'Artefatos produzidos' tem {totalItems} item(s)");
      }
    }

    return result;
  }

  private static Dictionary<string, string> SplitBlocks(string text)
  {
    var normalized = MarkdownSectionParser.Normalize(text);
    var blocks = new Dictionary<string, string>(StringComparer.Ordinal);
    var matches = Regex.Matches(normalized, @"^(?:##|###)\s+(.+?)\s*$", RegexOptions.Multiline);
    for (var i = 0; i < matches.Count; i++)
    {
      var header = matches[i].Groups[1].Value.Trim();
      var start = matches[i].Index + matches[i].Length;
      var end = i + 1 < matches.Count ? matches[i + 1].Index : normalized.Length;
      blocks[header.ToLowerInvariant()] = normalized[start..end].Trim();
    }
    return blocks;
  }

  private static string? FindBlock(Dictionary<string, string> blocks, string requiredHeader)
  {
    var target = MarkdownSectionParser.Normalize(requiredHeader);
    if (blocks.TryGetValue(target, out var exact)) return exact;
    foreach (var (h, body) in blocks)
    {
      var clean = Regex.Replace(h, @"^\d+\.\s*", string.Empty).Trim();
      if (clean == target) return body;
      if (clean.Contains(target, StringComparison.Ordinal)) return body;
    }
    return null;
  }
}
