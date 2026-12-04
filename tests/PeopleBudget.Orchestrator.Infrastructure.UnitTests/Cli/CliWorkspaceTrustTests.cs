using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// Confianca na pasta para a sessao que o orquestrador dispara.
///
/// <para>Medido em 04/10/2026 com o Gemini 0.55.1: em pasta nao confiavel a entrada do gateway
/// aparece como desabilitada; com a variavel, conecta.</para>
/// </summary>
public class CliWorkspaceTrustTests
{
  [Theory]
  [InlineData("gemini")]
  [InlineData("GEMINI")]
  [InlineData("  gemini ")]
  public void Gemini_RecebeAConfiancaNaPasta(string cliTool)
    => Assert.Equal("true", CliWorkspaceTrust.EnvironmentFor(cliTool)[CliWorkspaceTrust.GeminiTrustEnvVar]);

  [Theory]
  [InlineData("claude")]
  [InlineData("codex")]
  [InlineData("copilot")]
  [InlineData("")]
  public void DemaisFerramentas_NaoRecebemVariavel(string cliTool)
    => Assert.Empty(CliWorkspaceTrust.EnvironmentFor(cliTool));
}
