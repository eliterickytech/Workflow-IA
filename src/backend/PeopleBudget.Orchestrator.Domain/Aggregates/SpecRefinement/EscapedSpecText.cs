using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.SpecRefinement;

/// <summary>
/// Texto do refinamento que chegou ainda escapado como string JSON (<c>\n</c>, <c>\"</c>
/// literais): acontece quando a saida <c>stream-json</c> da CLI nao foi lida e as tags
/// [MENSAGEM]/[ARTEFATO] foram recortadas do JSON cru. Gravado assim, quebrava a conversa, o
/// documento na tela e a publicacao no Jira.
/// </summary>
public static partial class EscapedSpecText
{
  [GeneratedRegex(@"\\(u[0-9a-fA-F]{4}|[nrt""\\/])")]
  private static partial Regex JsonEscapeRegex();

  /// <summary>
  /// Decodifica os escapes JSON so quando os <c>\n</c> literais superam as quebras reais: um
  /// documento que cita <c>\n</c> de proposito continua intacto.
  /// </summary>
  public static string Unescape(string text)
  {
    if (string.IsNullOrEmpty(text))
      return text;

    var escaped = Regex.Matches(text, @"\\n").Count;
    if (escaped == 0 || escaped <= text.Count(c => c == '\n'))
      return text;

    return JsonEscapeRegex().Replace(text, m => m.Groups[1].Value switch
    {
      "n" => "\n",
      "r" => "\r",
      "t" => "\t",
      var u when u[0] == 'u' => ((char)Convert.ToInt32(u[1..], 16)).ToString(),
      var other => other,
    });
  }
}
