using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// Esforco de raciocinio repassado a CLI (RIC-257).
///
/// <para>Mexe no custo pelo PEDAGIO, nao pelo que o raciocinio escreve: na DRHORCAMENTO-9532
/// toda a saida foi 0,37% do consumo, enquanto cada uma das 172 idas ao modelo releu uma janela
/// de 313 mil tokens em media. Foram 116 blocos de raciocinio para 52 acoes.</para>
/// </summary>
public class CliEffortArgsTests
{
  private static string[] Args(string? effort, string tool = "claude", params string[] extra)
    => CliSessionManager.EffortArgs(tool, effort, extra);

  [Theory]
  [InlineData("low")]
  [InlineData("medium")]
  [InlineData("high")]
  [InlineData("xhigh")]
  [InlineData("max")]
  public void NivelValido_ShouldPassarOArgumento(string nivel)
    => Assert.Equal(["--effort", nivel], Args(nivel));

  /// <summary>Configuracao costuma chegar com caixa e espaco de quem digitou.</summary>
  [Theory]
  [InlineData("Medium")]
  [InlineData("  MEDIUM  ")]
  public void NivelComCaixaOuEspaco_ShouldNormalizar(string nivel)
    => Assert.Equal(["--effort", "medium"], Args(nivel));

  /// <summary>
  /// Nivel invalido e OMITIDO, nao lanca nem e corrigido para um palpite. Derrubar a execucao
  /// por uma palavra digitada errada trocaria um ajuste fino por uma parada; e escolher um nivel
  /// no lugar do operador mudaria o consumo sem ninguem pedir. Sem argumento, a ferramenta usa o
  /// proprio padrao, que e o comportamento anterior a esta opcao.
  /// </summary>
  [Theory]
  [InlineData("medio")]
  [InlineData("altissimo")]
  [InlineData("2")]
  public void NivelInvalido_ShouldOmitirSemLancar(string nivel)
    => Assert.Empty(Args(nivel));

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void SemNivel_ShouldOmitir(string? nivel)
    => Assert.Empty(Args(nivel));

  /// <summary>So a claude aceita; para as outras nao ha equivalente a emular.</summary>
  [Theory]
  [InlineData("codex")]
  [InlineData("gemini")]
  [InlineData("copilot")]
  public void OutrasClis_ShouldOmitir(string tool)
    => Assert.Empty(Args("medium", tool));

  /// <summary>Quem ja passou o argumento a mao decide sozinho.</summary>
  [Fact]
  public void ArgumentoJaInformado_ShouldNaoDuplicar()
    => Assert.Empty(Args("medium", "claude", "--effort", "high"));

  /// <summary>Na linha de comando montada, o esforco precisa vir antes do separador; depois
  /// dele a CLI le tudo como texto do prompt.</summary>
  [Fact]
  public void NaLinhaMontada_VemAntesDoSeparador()
  {
    var args = CliSessionManager.BuildResumeArgs(
      "claude", "prompt", new CliConversation(Guid.NewGuid(), false), [],
      jsonOutput: true, effort: "medium");

    Assert.Contains("--effort", args);
    Assert.True(Array.IndexOf(args, "--effort") < Array.IndexOf(args, "--"));
  }
}
