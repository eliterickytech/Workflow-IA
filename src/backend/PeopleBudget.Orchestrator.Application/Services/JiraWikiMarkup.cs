using System.Text;
using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// Converte o markdown dos artefatos do Spec Assistant para JIRA WIKI MARKUP
/// (Jira Server/DC 8.x) — publicacao SEMPRE na linguagem do tracker, sem
/// tabela quebrada nem texto desformatado. PURO (string -> string).
/// </summary>
public static partial class JiraWikiMarkup
{
  [GeneratedRegex(@"^(#{1,4})\s+(.*)$")]
  private static partial Regex HeadingRegex();

  [GeneratedRegex(@"\*\*([^*]+)\*\*")]
  private static partial Regex BoldRegex();

  [GeneratedRegex(@"(?<![\w*])\*([^*\s][^*]*?)\*(?!\*)")]
  private static partial Regex ItalicRegex();

  [GeneratedRegex(@"`([^`]+)`")]
  private static partial Regex InlineCodeRegex();

  [GeneratedRegex(@"\[([^\]]+)\]\(([^)]+)\)")]
  private static partial Regex LinkRegex();

  /// <summary>Celula vazia some no Jira e desalinha a linha: vai um espaco.</summary>
  private static string Cell(string content) => content.Length == 0 ? " " : content;

  public static string Convert(string markdown)
  {
    var lines = markdown.Replace("\r\n", "\n").Split('\n');
    var sb = new StringBuilder();
    var inFence = false;
    List<string[]>? table = null;

    void FlushTable()
    {
      if (table is null || table.Count == 0) { table = null; return; }
      sb.AppendLine("||" + string.Join("||", table[0].Select(Cell)) + "||");
      for (var r = 1; r < table.Count; r++)
        sb.AppendLine("|" + string.Join("|", table[r].Select(Cell)) + "|");
      table = null;
    }

    foreach (var raw in lines)
    {
      var line = raw.TrimEnd();

      var fence = Regex.Match(line, @"^\s*```\s*(\w*)\s*$");
      if (fence.Success)
      {
        FlushTable();
        if (!inFence)
        {
          var lang = fence.Groups[1].Value;
          sb.AppendLine(lang.Length > 0 && lang != "gherkin" ? $"{{code:{lang}}}" : "{code}");
          inFence = true;
        }
        else
        {
          sb.AppendLine("{code}");
          inFence = false;
        }
        continue;
      }
      if (inFence) { sb.AppendLine(raw); continue; }

      var trimmed = line.Trim();

      if (trimmed.StartsWith('|') && trimmed.EndsWith("|") && trimmed.Length > 1)
      {
        if (Regex.IsMatch(trimmed, @"^\|[\s:|-]+\|$")) continue;
        var cells = Regex.Split(trimmed.Trim('|'), @"(?<!\\)\|")
          .Select(c => Inline(c.Replace("\\|", "|").Trim()))
          .ToArray();
        table ??= new List<string[]>();
        table.Add(cells);
        continue;
      }
      FlushTable();

      if (trimmed.Length == 0) { sb.AppendLine(); continue; }

      if (Regex.IsMatch(trimmed, @"^(---+|\*\*\*+|___+)$")) { sb.AppendLine("----"); continue; }

      var h = HeadingRegex().Match(trimmed);
      if (h.Success)
      {
        sb.AppendLine($"h{h.Groups[1].Value.Length}. {Inline(h.Groups[2].Value)}");
        continue;
      }

      var chk = Regex.Match(trimmed, @"^[-*]\s+\[( |x|X)\]\s+(.*)$");
      if (chk.Success)
      {
        var mark = chk.Groups[1].Value.Trim().Length > 0 ? "(/)" : "( )";
        sb.AppendLine($"* {mark} {Inline(chk.Groups[2].Value)}");
        continue;
      }

      var ul = Regex.Match(raw, @"^(\s*)[-*]\s+(.*)$");
      if (ul.Success)
      {
        var depth = 1 + ul.Groups[1].Value.Length / 2;
        sb.AppendLine($"{new string('*', Math.Min(depth, 3))} {Inline(ul.Groups[2].Value)}");
        continue;
      }

      var ol = Regex.Match(raw, @"^(\s*)\d+[.)]\s+(.*)$");
      if (ol.Success)
      {
        var depth = 1 + ol.Groups[1].Value.Length / 2;
        sb.AppendLine($"{new string('#', Math.Min(depth, 3))} {Inline(ol.Groups[2].Value)}");
        continue;
      }

      sb.AppendLine(Inline(trimmed));
    }

    if (inFence) sb.AppendLine("{code}");
    FlushTable();
    return sb.ToString().TrimEnd() + "\n";
  }

  [GeneratedRegex(@"\uE000(\d+)\uE001")]
  private static partial Regex PlaceholderRegex();

  [GeneratedRegex(@"[\[\]{}]")]
  private static partial Regex WikiReservedRegex();

  /// <summary>
  /// Formatacao inline: negrito/italico/codigo/link. Codigo e link saem do texto por marcador
  /// (caracteres de uso privado U+E000/U+E001) antes de qualquer troca e voltam no fim ja na
  /// sintaxe do Jira, sem serem reformatados.
  ///
  /// <para>Fora do codigo, <c>[</c>, <c>]</c>, <c>{</c> e <c>}</c> sao escapados: no wiki do Jira
  /// <c>[PENDENTE: X]</c> vira link quebrado e <c>{X}</c> vira chamada de macro.</para>
  ///
  /// <para>O negrito tambem sai por marcador: convertido para <c>*X*</c>, a regra de italico o
  /// lia como <c>*X*</c> de markdown e publicava <c>_X_</c>.</para>
  /// </summary>
  internal static string Inline(string text)
  {
    var tokens = new List<string>();
    string Hold(string wiki)
    {
      tokens.Add(wiki);
      return $"\uE000{tokens.Count - 1}\uE001";
    }

    var s = InlineCodeRegex().Replace(text, m => Hold(Monospace(m.Groups[1].Value)));
    s = LinkRegex().Replace(s, m => Hold($"[{Escape(m.Groups[1].Value)}|{m.Groups[2].Value}]"));
    s = Escape(s);
    s = BoldRegex().Replace(s, m => Hold($"*{m.Groups[1].Value}*"));
    s = ItalicRegex().Replace(s, "_$1_");

    return PlaceholderRegex().Replace(s, m => tokens[int.Parse(m.Groups[1].Value)]);
  }

  private static string Escape(string text)
    => WikiReservedRegex().Replace(text, m => "\\" + m.Value);

  /// <summary>
  /// Codigo inline em <c>{{ }}</c>. Chave dentro do codigo fecharia o bloco antes da hora e
  /// barra vertical partiria a celula da tabela: esses caracteres vao escapados.
  /// </summary>
  private static string Monospace(string code)
    => "{{" + Regex.Replace(code, @"[{}|\[\]]", m => "\\" + m.Value) + "}}";
}
