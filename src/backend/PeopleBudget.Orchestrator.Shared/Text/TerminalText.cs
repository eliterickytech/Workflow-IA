using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Shared.Text;

/// <summary>
/// Limpa a saida de uma CLI que passou por PTY, transformando "desenho de tela" em texto.
///
/// <para>O PTY entrega o que um terminal renderizaria, nao um fluxo de texto: a saida de um
/// passo chegou com <c>ESC[2J</c> (limpa tela), <c>ESC[3;1H</c> (posiciona cursor) e
/// <c>ESC]0;titulo BEL</c> (titulo da janela) no meio das frases. Isso vazava para o parser de
/// campos estruturados, para os artefatos gravados em disco e para o resumo que o operador le
/// na tela (RIC-227, Frente 8).</para>
///
/// <para>A limpeza acontece no CONSUMO, nunca na captura: o stream ao vivo e o log continuam
/// recebendo exatamente o que a ferramenta emitiu — do contrario perderiamos a evidencia de
/// como ela se comportou.</para>
/// </summary>
public static partial class TerminalText
{
  /// <summary>CSI: <c>ESC[</c> + parametros + letra final (cursor, cor, limpeza de tela).</summary>
  [GeneratedRegex(@"\x1B\[[0-9;?]*[ -/]*[@-~]", RegexOptions.Compiled)]
  private static partial Regex ControlSequence();

  /// <summary>OSC: <c>ESC]</c> ... terminado por BEL ou <c>ESC\</c> (titulo de janela).</summary>
  [GeneratedRegex(@"\x1B\][^\x07\x1B]*(?:\x07|\x1B\\)", RegexOptions.Compiled)]
  private static partial Regex OperatingSystemCommand();

  /// <summary>Sequencias de dois caracteres iniciadas por ESC que sobram (ex.: <c>ESC=</c>).</summary>
  [GeneratedRegex(@"\x1B[@-Z\\-_=>]", RegexOptions.Compiled)]
  private static partial Regex ShortEscape();

  /// <summary>Controles C0 que nao carregam texto. Tab, LF e CR ficam.</summary>
  [GeneratedRegex(@"[\x00-\x08\x0B\x0C\x0E-\x1F\x7F]", RegexOptions.Compiled)]
  private static partial Regex NonPrintable();

  /// <summary>
  /// Devolve o texto sem sequencias de terminal. Entrada vazia volta como veio; entrada sem
  /// escape nenhum atravessa sem alteracao.
  /// </summary>
  public static string Strip(string? value)
  {
    if (string.IsNullOrEmpty(value))
      return value ?? string.Empty;

    if (!value.Contains('\x1B') && !HasNonPrintable(value))
      return value;

    var cleaned = OperatingSystemCommand().Replace(value, string.Empty);
    cleaned = ControlSequence().Replace(cleaned, string.Empty);
    cleaned = ShortEscape().Replace(cleaned, string.Empty);
    cleaned = NonPrintable().Replace(cleaned, string.Empty);

    return cleaned;
  }

  private static bool HasNonPrintable(string value)
  {
    foreach (var character in value)
    {
      if (character is '\t' or '\n' or '\r')
        continue;

      if (char.IsControl(character))
        return true;
    }

    return false;
  }
}
