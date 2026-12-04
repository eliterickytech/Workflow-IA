using PeopleBudget.Orchestrator.Shared.Text;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Text;

/// <summary>
/// Limpeza da saida de terminal (RIC-227, Frente 8).
///
/// O PTY entrega o que um terminal RENDERIZARIA, nao um fluxo de texto. A saida real de um
/// passo de 03/08 chegou com <c>ESC[2J</c> (limpa tela), <c>ESC[3;1H</c> (posiciona cursor) e
/// <c>ESC]0;claude BEL</c> (titulo da janela) no meio das frases. Isso vazava para o parser de
/// campos, para os artefatos gravados e para o resumo que o operador le na tela.
/// </summary>
public class TerminalTextTests
{
  private const string Esc = "\x1B";
  private const string Bel = "\x07";

  [Fact]
  public void Strip_RealPtyOutput_KeepsOnlyTheText()
  {
    var raw = $"{Esc}[2J{Esc}[H{Esc}]0;claude{Bel}**Step 1 concluido**"
      + $"{Esc}[3;1H**Artefato:** business-context.md";

    var cleaned = TerminalText.Strip(raw);

    Assert.Equal("**Step 1 concluido****Artefato:** business-context.md", cleaned);
  }

  /// <summary>
  /// O caso que motivou a correcao: com escape no meio, o bloco cercado nao e reconhecido pelo
  /// parser de campos — e sem campo emitido o fluxo nao roteia.
  /// </summary>
  [Fact]
  public void Strip_FencedBlockWithEscapes_BecomesParseable()
  {
    var raw = $"```step-fields{Esc}[13;1H\n{{\"aderencia_refinamento\": \"92\"}}\n```";

    var cleaned = TerminalText.Strip(raw);

    Assert.Equal("```step-fields\n{\"aderencia_refinamento\": \"92\"}\n```", cleaned);
  }

  [Theory]
  [InlineData("[31mvermelho[0m", "vermelho")]
  [InlineData("[1;32mverde negrito[0m", "verde negrito")]
  [InlineData("linha[Kfim", "linhafim")]
  [InlineData("[?25lsem cursor[?25h", "sem cursor")]
  public void Strip_RemovesControlSequences(string rawWithoutEsc, string expected)
  {
    var raw = rawWithoutEsc.Replace("[", Esc + "[", StringComparison.Ordinal);

    Assert.Equal(expected, TerminalText.Strip(raw));
  }

  /// <summary>Titulo de janela termina em BEL ou em <c>ESC\</c>; as duas formas saem.</summary>
  [Fact]
  public void Strip_RemovesWindowTitleEndingInBel()
    => Assert.Equal("texto", TerminalText.Strip($"{Esc}]0;titulo{Bel}texto"));

  [Fact]
  public void Strip_RemovesWindowTitleEndingInStringTerminator()
    => Assert.Equal("texto", TerminalText.Strip($"{Esc}]0;titulo{Esc}\\texto"));

  /// <summary>Quebra de linha, tabulacao e retorno sobrevivem: sao conteudo, nao controle.</summary>
  [Fact]
  public void Strip_KeepsLineBreaksAndTabs()
  {
    var raw = "linha 1\nlinha 2\tcoluna\r\nlinha 3";

    Assert.Equal(raw, TerminalText.Strip(raw));
  }

  /// <summary>Texto sem escape atravessa identico — a limpeza nao pode alterar saida normal.</summary>
  [Theory]
  [InlineData("texto simples")]
  [InlineData("acentos: coracao, orcamento, implantadora")]
  [InlineData("**markdown** com `codigo` e [link](url)")]
  [InlineData("")]
  public void Strip_PlainText_PassesThroughUnchanged(string raw)
    => Assert.Equal(raw, TerminalText.Strip(raw));

  [Fact]
  public void Strip_Null_ReturnsEmpty()
    => Assert.Equal(string.Empty, TerminalText.Strip(null));

  /// <summary>Controle avulso sem ESC tambem sai (o PTY emite BEL sozinho).</summary>
  [Fact]
  public void Strip_RemovesStrayControlCharacters()
    => Assert.Equal("texto", TerminalText.Strip($"te{Bel}xto"));
}
