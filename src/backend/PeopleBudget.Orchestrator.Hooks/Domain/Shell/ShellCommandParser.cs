using System.Text;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Shell;

/// <summary>
/// Parsing de linha de comando shell — PURO (string -> tokens), compartilhado
/// pelos guards que inspecionam comandos Bash (HOOKS-3: precisao por segmento).
/// </summary>
public static class ShellCommandParser
{
  /// <summary>Quebra por &amp;&amp;, ||, ;, |, newline — respeitando aspas simples/duplas.</summary>
  public static List<string> SplitSegments(string command)
  {
    var segments = new List<string>();
    var cur = new StringBuilder();
    char? quote = null;
    for (var i = 0; i < command.Length; i++)
    {
      var ch = command[i];
      if (quote is not null)
      {
        cur.Append(ch);
        if (ch == quote) quote = null;
        continue;
      }
      if (ch is '"' or '\'')
      {
        quote = ch;
        cur.Append(ch);
        continue;
      }
      if (i + 1 < command.Length && (ch == '&' && command[i + 1] == '&' || ch == '|' && command[i + 1] == '|'))
      {
        segments.Add(cur.ToString());
        cur.Clear();
        i++;
        continue;
      }
      if (ch is ';' or '|' or '\n')
      {
        segments.Add(cur.ToString());
        cur.Clear();
        continue;
      }
      cur.Append(ch);
    }
    if (cur.ToString().Trim().Length > 0) segments.Add(cur.ToString());
    return segments;
  }

  /// <summary>Tokeniza por espacos respeitando aspas. O conteudo entre aspas vira UM
  /// token (sem as aspas) — logo um `-n` dentro de "..." nao vira token isolado.</summary>
  public static List<string> Tokenize(string segment)
  {
    var tokens = new List<string>();
    var cur = new StringBuilder();
    char? quote = null;
    var hasChar = false;
    foreach (var ch in segment)
    {
      if (quote is not null)
      {
        if (ch == quote) quote = null;
        else cur.Append(ch);
        hasChar = true;
      }
      else if (ch is '"' or '\'')
      {
        quote = ch;
        hasChar = true;
      }
      else if (char.IsWhiteSpace(ch))
      {
        if (hasChar)
        {
          tokens.Add(cur.ToString());
          cur.Clear();
          hasChar = false;
        }
      }
      else
      {
        cur.Append(ch);
        hasChar = true;
      }
    }
    if (hasChar) tokens.Add(cur.ToString());
    return tokens;
  }
}
