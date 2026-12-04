using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

/// <summary>
/// Le os criterios de aceite da descricao da ISSUE para o checklist da execucao.
///
/// <para>A secao e reconhecida pelo titulo, com ou sem acento e emoji: "Criterios de Aceite",
/// "Criterio de Aceitacao" ou "Acceptance Criteria", em titulo wiki do Jira (<c>h2. ✅ Critérios de
/// Aceite</c>), titulo Markdown (<c>## Criterios de Aceite</c>) ou linha sozinha (<c>*Critérios de
/// Aceite:*</c>). A secao termina no proximo titulo de nivel 1 ou 2 (ou de nivel igual ou superior ao
/// da propria secao).</para>
///
/// <para>Cada item de lista de primeiro nivel vira um criterio: lista numerada (<c># item</c>,
/// <c>1. item</c>) ou de marcadores (<c>* item</c>, <c>- item</c>). Subitens entram no criterio de
/// cima. Sem lista, cada linha de texto (ou linha de tabela) da secao vira um criterio. A marcacao
/// wiki (negrito, links, codigo, emoticons, caixas de selecao) e removida.</para>
/// </summary>
public static partial class AcceptanceCriteriaParser
{
  /// <summary>Criterios devolvidos, no maximo.</summary>
  public const int MaxCriteria = 40;

  private static readonly string[] SectionNames =
  [
    "criterios de aceite", "criterio de aceite", "criterios de aceitacao", "criterio de aceitacao",
    "acceptance criteria", "acceptance criterion",
  ];

  [GeneratedRegex(@"^\s*h([1-6])\.\s*(.*)$", RegexOptions.IgnoreCase)]
  private static partial Regex WikiHeading();

  [GeneratedRegex(@"^\s*(#{1,6})\s+(.*)$")]
  private static partial Regex MarkdownHeading();

  [GeneratedRegex(@"^(\s*)([#*\-]+)\s+(.*)$")]
  private static partial Regex BulletItem();

  [GeneratedRegex(@"^(\s*)\d+[.)]\s+(.*)$")]
  private static partial Regex NumberedItem();

  [GeneratedRegex(@"^\s*(\[[ xX]?\]|\((/|x|!|on|off|\?|i|y|n|\+|-)\))\s*", RegexOptions.IgnoreCase)]
  private static partial Regex LeadingCheckbox();

  [GeneratedRegex(@"\[([^\[\]|]+)\|[^\[\]]+\]")]
  private static partial Regex WikiLinkWithText();

  [GeneratedRegex(@"\{color(:[^}]*)?\}|\{noformat\}|\{code(:[^}]*)?\}|\{quote\}")]
  private static partial Regex WikiMacros();

  [GeneratedRegex(@"\{\{(.+?)\}\}")]
  private static partial Regex WikiMonospace();

  [GeneratedRegex(@"(?<![\w*])\*(?!\s)([^*]+?)\*(?![\w*])")]
  private static partial Regex WikiBold();

  [GeneratedRegex(@"(?<![\w_])_(?!\s)([^_]+?)_(?![\w_])")]
  private static partial Regex WikiItalic();

  [GeneratedRegex(@"\((/|x|!|on|off|\?|i|y|n|\+|-|\*)\)", RegexOptions.IgnoreCase)]
  private static partial Regex WikiEmoticon();

  [GeneratedRegex(@"\s+")]
  private static partial Regex Spaces();

  /// <summary>Criterios de aceite da descricao; lista vazia quando a ISSUE nao tem a secao ou ela esta vazia.</summary>
  /// <param name="description">Descricao da ISSUE (wiki do Jira ou Markdown).</param>
  public static IReadOnlyList<string> Parse(string? description)
  {
    if (string.IsNullOrWhiteSpace(description)) return [];

    var lines = description.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
    var start = -1;
    var sectionLevel = 6;
    var markdown = false;
    for (var index = 0; index < lines.Length && start < 0; index++)
    {
      if (SectionHeading(lines[index]) is { } level)
      {
        start = index + 1;
        sectionLevel = level;
        markdown = MarkdownHeading().IsMatch(lines[index]) && !WikiHeading().IsMatch(lines[index]);
      }
    }
    if (start < 0) return [];

    var limit = Math.Max(2, sectionLevel);
    var body = new List<string>();
    for (var index = start; index < lines.Length; index++)
    {
      var level = HeadingLevel(lines[index], markdown);
      if (level is { } found && found <= limit) break;
      if (level is null) body.Add(lines[index]);
    }

    var items = ListItems(body);
    if (items.Count == 0) items = PlainLines(body);
    return items.Select(Clean).Where(text => text.Length > 0)
      .Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxCriteria).ToList();
  }

  /// <summary>Texto do titulo sem acento, emoji, pontuacao e caixa (comparacao do nome da secao).</summary>
  public static string Normalize(string text)
  {
    var decomposed = (text ?? string.Empty).Normalize(NormalizationForm.FormD);
    var builder = new StringBuilder(decomposed.Length);
    foreach (var c in decomposed)
    {
      var category = CharUnicodeInfo.GetUnicodeCategory(c);
      if (category == UnicodeCategory.NonSpacingMark) continue;
      builder.Append(char.IsLetterOrDigit(c) && c < 128 ? char.ToLowerInvariant(c) : ' ');
    }
    return Spaces().Replace(builder.ToString(), " ").Trim();
  }

  /// <summary>Nivel do titulo quando a linha abre a secao de criterios; null quando nao abre.</summary>
  private static int? SectionHeading(string line)
  {
    var wiki = WikiHeading().Match(line);
    if (wiki.Success)
      return IsSectionName(wiki.Groups[2].Value) ? int.Parse(wiki.Groups[1].Value, CultureInfo.InvariantCulture) : null;

    var markdown = MarkdownHeading().Match(line);
    if (markdown.Success && IsSectionName(markdown.Groups[2].Value))
      return markdown.Groups[1].Value.Length;

    var normalized = Normalize(line);
    return normalized.Length > 0 && SectionNames.Contains(normalized) ? 6 : null;
  }

  /// <summary>Nivel do titulo da linha; null para linha comum. Em secao Markdown, <c>#</c> e titulo; em
  /// wiki do Jira, <c>#</c> e item de lista numerada e so <c>hN.</c> (ou outro titulo de criterios) conta.</summary>
  private static int? HeadingLevel(string line, bool markdown)
  {
    var wiki = WikiHeading().Match(line);
    if (wiki.Success) return int.Parse(wiki.Groups[1].Value, CultureInfo.InvariantCulture);
    if (markdown && MarkdownHeading().Match(line) is { Success: true } heading) return heading.Groups[1].Value.Length;
    return SectionHeading(line);
  }

  private static bool IsSectionName(string title)
  {
    var normalized = Normalize(title);
    return SectionNames.Any(name => normalized.StartsWith(name, StringComparison.Ordinal)
      || normalized.Contains(" " + name, StringComparison.Ordinal));
  }

  private static List<string> ListItems(IEnumerable<string> body)
  {
    var parsed = new List<(int Depth, string Text)>();
    foreach (var line in body)
    {
      var numbered = NumberedItem().Match(line);
      if (numbered.Success)
      {
        parsed.Add((1 + numbered.Groups[1].Value.Length / 2, numbered.Groups[2].Value));
        continue;
      }
      var bullet = BulletItem().Match(line);
      if (bullet.Success)
        parsed.Add((bullet.Groups[2].Value.Length + bullet.Groups[1].Value.Length / 2, bullet.Groups[3].Value));
    }
    if (parsed.Count == 0) return [];

    var top = parsed.Min(p => p.Depth);
    var items = new List<string>();
    foreach (var (depth, text) in parsed)
    {
      if (depth == top || items.Count == 0) items.Add(text);
      else if (Clean(text) is { Length: > 0 } sub) items[^1] = $"{items[^1].TrimEnd()}; {sub}";
    }
    return items;
  }

  private static List<string> PlainLines(IEnumerable<string> body)
  {
    var items = new List<string>();
    foreach (var raw in body)
    {
      var line = raw.Trim();
      if (line.Length == 0 || line.StartsWith("----", StringComparison.Ordinal) || line.StartsWith("||", StringComparison.Ordinal))
        continue;
      if (line.StartsWith('|'))
      {
        var cells = line.Trim('|').Split('|').Select(c => c.Trim()).Where(c => c.Length > 0);
        line = string.Join(" - ", cells);
      }
      items.Add(line);
    }
    return items;
  }

  private static string Clean(string text)
  {
    var value = LeadingCheckbox().Replace(text ?? string.Empty, string.Empty);
    value = WikiLinkWithText().Replace(value, "$1");
    value = WikiMacros().Replace(value, string.Empty);
    value = WikiMonospace().Replace(value, "$1");
    value = WikiBold().Replace(value, "$1");
    value = WikiItalic().Replace(value, "$1");
    value = WikiEmoticon().Replace(value, string.Empty);
    value = value.Replace("[", string.Empty).Replace("]", string.Empty);
    value = new string(value.Where(c => !IsSymbol(c)).ToArray());
    return Spaces().Replace(value, " ").Trim().TrimEnd(';').Trim();
  }

  /// <summary>Emoji e pictogramas (inclusive os pares substitutos e o seletor de variacao).</summary>
  private static bool IsSymbol(char c)
  {
    if (char.IsSurrogate(c) || c == '️' || c == '‍') return true;
    var category = CharUnicodeInfo.GetUnicodeCategory(c);
    return category == UnicodeCategory.OtherSymbol;
  }
}
