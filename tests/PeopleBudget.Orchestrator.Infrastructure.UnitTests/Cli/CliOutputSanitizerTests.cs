
namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// RIC-229. As entradas destes testes sao TRECHOS REAIS observados na tela em
/// 05/08/2026, quando cromo de terminal vazou para a resposta que o usuario leu.
/// A particularidade e que as sequencias chegam SEM o byte ESC — algo antes ja o
/// removeu — e por isso as regexes que exigiam <c>\x1B</c> nao pegavam nada.
/// </summary>
public class CliOutputSanitizerTests
{
  private const string Esc = "\u001b";

  [Fact]
  public void RemovesOrphanWindowTitleWithExecutablePath()
  {
    var raw = @"Sua pergunta cruza duas co  ]0:C:\nvm4w\nodejs\node.exe  isas que vivem em lugares diferentes";

    var clean = CliOutputSanitizer.Clean(raw);

    Assert.DoesNotContain("node.exe", clean);
    Assert.DoesNotContain("]0:", clean);
    Assert.Contains("Sua pergunta cruza duas co", clean);
  }

  [Theory]
  [InlineData("antes [?25l depois", "antes depois")]
  [InlineData("antes [?25h depois", "antes depois")]
  [InlineData("antes [4;1H depois", "antes depois")]
  [InlineData("antes [8;1H depois", "antes depois")]
  [InlineData("antes [2J depois", "antes depois")]
  public void RemovesOrphanCsiSequences(string raw, string expected)
  {
    Assert.Equal(expected, CliOutputSanitizer.Clean(raw));
  }

  [Fact]
  public void RemovesSequencesThatStillCarryTheEscapeByte()
  {
    var raw = $"{Esc}[31mvermelho{Esc}[0m e {Esc}]0;titulo\u0007fim";

    var clean = CliOutputSanitizer.Clean(raw);

    Assert.Equal("vermelho e fim", clean);
  }

  /// <summary>Sequencia OSC sem o BEL terminador — era esse o caso que sobrava
  /// inteiro no texto, porque a regex antiga exigia o terminador.</summary>
  [Fact]
  public void RemovesUnterminatedOscWithoutCrossingTheLine()
  {
    var raw = $"linha um {Esc}]0;titulo sem terminador\nlinha dois";

    var clean = CliOutputSanitizer.Clean(raw);

    Assert.Contains("linha um", clean);
    Assert.Contains("linha dois", clean);
    Assert.DoesNotContain("titulo sem terminador", clean);
  }

  /// <summary>A protecao que justifica exigir digito apos o colchete: markdown
  /// legitimo nao pode ser comido pela limpeza.</summary>
  [Theory]
  [InlineData("veja o [documento](http://x) aqui")]
  [InlineData("conforme a fonte [1] e a fonte [2]")]
  [InlineData("a lista [a, b, c] continua")]
  [InlineData("1. Primeira pergunta\n2. Segunda pergunta")]
  public void PreservesLegitimateMarkdown(string raw)
  {
    Assert.Equal(raw, CliOutputSanitizer.Clean(raw));
  }

  [Fact]
  public void CollapsesLeftoverSpacingWhereSequencesWereRemoved()
  {
    var clean = CliOutputSanitizer.Clean("palavra [?25l   [?25h outra");

    Assert.Equal("palavra outra", clean);
  }

  [Fact]
  public void HandlesNullAndEmpty()
  {
    Assert.Equal(string.Empty, CliOutputSanitizer.Clean(null));
    Assert.Equal(string.Empty, CliOutputSanitizer.Clean("   "));
  }
}
