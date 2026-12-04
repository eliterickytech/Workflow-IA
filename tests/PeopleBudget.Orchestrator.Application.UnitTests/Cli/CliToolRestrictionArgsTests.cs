using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
namespace PeopleBudget.Orchestrator.Application.UnitTests.Cli;

/// <summary>
/// A trava de ferramenta da sessao Script (RIC-229, Fase D).
///
/// O risco concreto: a sessao gera scripts de `update` e a CLI roda com auto-aprovacao.
/// Um modelo que acabou de escrever o script fica a um passo de executa-lo, e com shell
/// liberado ele alcanca um `mongosh` local. A instrucao no prompt nao segura isso.
/// </summary>
public class CliToolRestrictionArgsTests
{
  [Fact]
  public void Claude_ShouldRestringirParaLeitura()
  {
    var args = CliToolRestrictionArgs.For("claude");

    Assert.NotNull(args);
    Assert.Equal("--allowedTools", args[0]);
    Assert.Contains("Read", args[1]);
    Assert.Contains("product_db_", args[1]);
  }

  /// <summary>Shell fora da allowlist e o ponto inteiro: e por ele que um mongosh local
  /// seria alcancado.</summary>
  [Theory]
  [InlineData("Bash")]
  [InlineData("Execute")]
  [InlineData("Write")]
  [InlineData("Edit")]
  public void Claude_NaoDeveLiberarEscritaNemShell(string forbidden)
    => Assert.DoesNotContain(forbidden, CliToolRestrictionArgs.For("claude")![1]);

  /// <summary>
  /// Ferramenta sem o recurso devolve null, NAO vazio. Vazio seria lido como "nao
  /// precisa de argumento" e a sessao seguiria destravada — exatamente o que nao pode
  /// acontecer.
  /// </summary>
  [Theory]
  [InlineData("codex")]
  [InlineData("gemini")]
  [InlineData("copilot")]
  [InlineData("ferramenta-desconhecida")]
  [InlineData("")]
  public void FerramentaSemSuporte_ShouldDevolverNull(string cliTool)
  {
    Assert.Null(CliToolRestrictionArgs.For(cliTool));
    Assert.False(CliToolRestrictionArgs.Supports(cliTool));
  }

  [Theory]
  [InlineData("CLAUDE")]
  [InlineData("  claude  ")]
  public void Nome_ShouldSerNormalizado(string cliTool)
    => Assert.True(CliToolRestrictionArgs.Supports(cliTool));

  [Fact]
  public void SupportedTools_ShouldListarSomenteAsQueGarantem()
    => Assert.Equal(["claude"], CliToolRestrictionArgs.SupportedTools());
}
