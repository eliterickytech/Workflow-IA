namespace PeopleBudget.Orchestrator.Hooks.Domain.Guards;

/// <summary>
/// Regra: nao inserir comentario inline (<c>//</c> ou <c>/* ... */</c>) em codigo
/// C#. O unico comentario permitido e o XML doc (<c>///</c> ou <c>/** ... */</c>)
/// sobre membros — convencao coding_standards_english_docs / "Nenhum comentario
/// inline".
/// Espelha o analyzer Roslyn PB0001 (a garantia de build); este hook e o feedback
/// rapido: ve so o trecho escrito NESTE turno (HOOKS-3), nunca acusa legado, e
/// distingue comentario real de <c>//</c> dentro de string / URL / char.
/// PURA: (filePath, editedText) -> HookDecision.
/// </summary>
public static class NoInlineCommentRule
{
  private static readonly HashSet<string> CodeExts =
    new(StringComparer.OrdinalIgnoreCase) { ".cs" };

  private const int SampleLimit = 10;

  /// <summary>Fallback embutido do template block-inline-comment.md.
  /// Vars: {{FILE_PATH}}, {{COUNT}}, {{LINES}}.</summary>
  public const string DefaultBlockTemplate =
    "[no_inline_comments] '{{FILE_PATH}}': o trecho escrito tem {{COUNT}} comentario(s) " +
    "inline (linha(s) do trecho: {{LINES}}).\n" +
    "Convencao do projeto: nenhum comentario inline. So `///` (XML doc) e permitido.\n" +
    "Remova os `//` e `/* */` — se o codigo precisa de explicacao, documente o membro " +
    "com `///` ou reescreva para ficar auto-explicativo.";

  /// <summary>Avalia o trecho recem-escrito. Bloqueia (EHookAction.Block) quando
  /// encontra ao menos um comentario inline banido em arquivo C#.</summary>
  public static HookDecision Evaluate(string filePath, string editedText, string? blockTemplate = null)
  {
    if (!CodeExts.Contains(Path.GetExtension(filePath))) return HookDecision.Allow();
    if (string.IsNullOrEmpty(editedText)) return HookDecision.Allow();

    var lines = ScanCommentLines(editedText);
    if (lines.Count == 0) return HookDecision.Allow();

    var sample = string.Join(", ", lines.Take(SampleLimit));
    if (lines.Count > SampleLimit) sample += ", ...";

    return HookDecision.Block(TemplateText.Substitute(
      blockTemplate ?? DefaultBlockTemplate,
      ("FILE_PATH", filePath),
      ("COUNT", lines.Count.ToString()),
      ("LINES", sample)));
  }

  /// <summary>Varre o buffer uma unica vez e devolve as linhas (1-based, relativas
  /// ao trecho) onde comeca um comentario inline banido. Ignora conteudo de string
  /// (comum, verbatim, interpolada e raw), char literal e XML doc (<c>///</c> /
  /// <c>/** */</c>).</summary>
  public static IReadOnlyList<int> ScanCommentLines(string text)
  {
    var hits = new List<int>();
    var line = 1;
    var i = 0;
    var n = text.Length;

    while (i < n)
    {
      var c = text[i];

      if (c == '\n') { line++; i++; continue; }

      if (c == '"')
      {
        i = c is '"' && i + 2 < n && text[i + 1] == '"' && text[i + 2] == '"'
          ? SkipRawString(text, i, ref line)
          : SkipQuoted(text, i, '"', verbatim: false, ref line);
        continue;
      }

      if (c == '@' && i + 1 < n && text[i + 1] == '"')
      {
        i = SkipQuoted(text, i + 1, '"', verbatim: true, ref line);
        continue;
      }

      if (c == '\'')
      {
        i = SkipQuoted(text, i, '\'', verbatim: false, ref line);
        continue;
      }

      if (c == '/' && i + 1 < n)
      {
        var next = text[i + 1];
        if (next == '/')
        {
          var third = i + 2 < n ? text[i + 2] : '\0';
          var fourth = i + 3 < n ? text[i + 3] : '\0';
          var isXmlDoc = third == '/' && fourth != '/';
          if (!isXmlDoc) hits.Add(line);
          i = SkipToLineEnd(text, i);
          continue;
        }

        if (next == '*')
        {
          var third = i + 2 < n ? text[i + 2] : '\0';
          var fourth = i + 3 < n ? text[i + 3] : '\0';
          var isXmlDoc = third == '*' && fourth != '/';
          if (!isXmlDoc) hits.Add(line);
          i = SkipBlockComment(text, i + 2, ref line);
          continue;
        }
      }

      i++;
    }

    return hits;
  }

  /// <summary>Pula uma string comum, verbatim ou char literal a partir da aspa/
  /// apostrofo de abertura. Devolve o indice logo apos o delimitador de fim.</summary>
  private static int SkipQuoted(string text, int open, char quote, bool verbatim, ref int line)
  {
    var n = text.Length;
    var i = open + 1;

    while (i < n)
    {
      var ch = text[i];

      if (ch == '\n')
      {
        line++;
        if (!verbatim) return i + 1;
        i++;
        continue;
      }

      if (verbatim)
      {
        if (ch == quote)
        {
          if (i + 1 < n && text[i + 1] == quote) { i += 2; continue; }
          return i + 1;
        }
        i++;
        continue;
      }

      if (ch == '\\') { i += 2; continue; }
      if (ch == quote) return i + 1;
      i++;
    }

    return n;
  }

  /// <summary>Pula uma raw string literal (<c>"""</c> ... <c>"""</c>, C# 11). O fim
  /// e uma sequencia de aspas com o mesmo tamanho da abertura.</summary>
  private static int SkipRawString(string text, int open, ref int line)
  {
    var n = text.Length;
    var quotes = 0;
    var i = open;
    while (i < n && text[i] == '"') { quotes++; i++; }

    var run = 0;
    while (i < n)
    {
      var ch = text[i];
      if (ch == '\n') { line++; run = 0; i++; continue; }
      if (ch == '"')
      {
        run++;
        i++;
        if (run == quotes && (i >= n || text[i] != '"')) return i;
        continue;
      }
      run = 0;
      i++;
    }

    return n;
  }

  /// <summary>Pula ate o proximo fim de linha, sem consumir o <c>\n</c> (o laco
  /// externo contabiliza a linha).</summary>
  private static int SkipToLineEnd(string text, int i)
  {
    var n = text.Length;
    while (i < n && text[i] != '\n') i++;
    return i;
  }

  /// <summary>Pula um comentario de bloco a partir do conteudo (logo apos
  /// <c>/*</c>), contabilizando quebras de linha ate <c>*/</c>.</summary>
  private static int SkipBlockComment(string text, int i, ref int line)
  {
    var n = text.Length;
    while (i < n)
    {
      var ch = text[i];
      if (ch == '\n') { line++; i++; continue; }
      if (ch == '*' && i + 1 < n && text[i + 1] == '/') return i + 2;
      i++;
    }

    return n;
  }
}
