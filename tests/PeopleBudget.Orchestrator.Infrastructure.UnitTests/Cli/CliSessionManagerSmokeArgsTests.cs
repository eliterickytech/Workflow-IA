using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// O teste de conexao (smoke) roda um prompt trivial headless que RESPONDE e
/// ENCERRA — cada CLI tem uma forma propria de execucao one-shot (claude/gemini/
/// copilot com -p; codex com o subcomando exec). Errar isso faz o "Testar agora"
/// do Portal travar em modo interativo ou falhar com comando desconhecido, entao
/// a tabela fica travada por teste (espelha CliSmokeTester.BuildSmokeCommand).
/// </summary>
public class CliSessionManagerSmokeArgsTests
{
  [Theory]
  [InlineData("claude", new[] { "-p", "responda apenas OK" })]
  [InlineData("codex", new[] { "exec", "responda apenas OK" })]
  [InlineData("copilot", new[] { "-p", "responda apenas OK", "--allow-all-tools" })]
  [InlineData("gemini", new[] { "-p", "responda apenas OK" })]
  public void BuildSmokeArgs_UsaAExecucaoOneShotDeCadaCli(string cliTool, string[] expected)
  {
    Assert.Equal(expected, CliSessionManager.BuildSmokeArgs(cliTool, "responda apenas OK"));
  }

  [Fact]
  public void BuildSmokeArgs_IgnoraCaixaDoNomeDaCli()
  {
    Assert.Equal(new[] { "exec", "oi" }, CliSessionManager.BuildSmokeArgs("Codex", "oi"));
  }

  [Fact]
  public void BuildSmokeArgs_ParaCliDesconhecida_Falha()
  {
    Assert.Throws<ArgumentException>(() => CliSessionManager.BuildSmokeArgs("ollama", "oi"));
  }
}
