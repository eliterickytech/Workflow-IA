using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Shared.Cli;

/// <summary>
/// Limpa o cromo de terminal que vem junto da saida das CLIs de LLM.
///
/// Dois formatos, e o segundo e o que escapava: as sequencias chegam **sem o byte
/// ESC**, porque algo no caminho ate aqui ja o removeu. Sobram os fragmentos crus no
/// meio do texto — foi assim que uma resposta ao usuario saiu com
/// <c>]0:C:\nvm4w\nodejs\node.exe</c>, <c>[?25l</c> e <c>[4;1H</c> embutidos
/// (observado em 05/08/2026, RIC-229).
///
/// Regex de sequencia orfa e sempre risco de falso positivo, entao cada uma exige
/// digito ou <c>?</c> logo apos o colchete: isso preserva markdown legitimo como
/// <c>[texto](url)</c> e citacoes <c>[1]</c>, que nao casam.
/// </summary>
public static class CliOutputSanitizer
{
  /// <summary>OSC com ESC. O terminador e opcional e a busca nao cruza linha: sem
  /// isso, uma sequencia sem BEL nao casava e sobrava inteira no texto.</summary>
  private static readonly Regex AnsiOsc = new(@"\x1B\][^\x07\x1B\n]*(?:\x07|\x1B\\)?", RegexOptions.Compiled);

  private static readonly Regex AnsiCsi = new(@"\x1B\[[0-?]*[ -/]*[@-~]", RegexOptions.Compiled);

  /// <summary>OSC orfa: titulo de janela que sobrou sem o ESC, do tipo
  /// <c>]0;C:\...\node.exe</c>. Vai ate o fim da linha ou ate o proximo espaco duplo.</summary>
  private static readonly Regex OrphanOsc = new(@"\]\d+[;:][^\n]*?\.exe\b", RegexOptions.Compiled);

  /// <summary>CSI orfa de modo privado: <c>[?25l</c>, <c>[?25h</c>.</summary>
  private static readonly Regex OrphanPrivateCsi = new(@"\[\?[0-9;]*[a-zA-Z]", RegexOptions.Compiled);

  /// <summary>CSI orfa de movimentacao/limpeza: <c>[4;1H</c>, <c>[2J</c>, <c>[1m</c>.
  /// Exige digito apos o colchete — <c>[1]</c> e <c>[texto]</c> nao casam.</summary>
  private static readonly Regex OrphanCsi = new(@"\[[0-9]+(?:;[0-9]+)*[A-HJKSTfhlm]", RegexOptions.Compiled);

  private static readonly Regex CtrlChars = new(@"[\x00-\x08\x0B\x0C\x0E-\x1F]", RegexOptions.Compiled);

  /// <summary>Colapsa o espaco em excesso que sobra onde as sequencias foram removidas.</summary>
  private static readonly Regex ExtraSpaces = new(@"[ \t]{2,}", RegexOptions.Compiled);

  public static string Clean(string? raw)
  {
    var text = raw ?? string.Empty;

    text = AnsiOsc.Replace(text, string.Empty);
    text = AnsiCsi.Replace(text, string.Empty);
    text = OrphanOsc.Replace(text, string.Empty);
    text = OrphanPrivateCsi.Replace(text, string.Empty);
    text = OrphanCsi.Replace(text, string.Empty);
    text = CtrlChars.Replace(text, string.Empty);
    text = ExtraSpaces.Replace(text, " ");

    return text.Trim();
  }
}
