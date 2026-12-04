using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// Cada CLI expoe o login em um lugar diferente (claude sob o grupo `auth`,
/// codex e copilot na raiz, gemini nem tem subcomando). Errar isso quebra o
/// device-flow do Portal com uma mensagem de "comando desconhecido", entao a
/// tabela fica travada por teste.
/// </summary>
public class CliSessionManagerLoginArgsTests
{
  [Theory]
  [InlineData("claude", new[] { "auth", "login" })]
  [InlineData("codex", new[] { "login" })]
  [InlineData("copilot", new[] { "login" })]
  public void BuildLoginArgs_UsaOComandoDeLoginDeCadaCli(string cliTool, string[] expected)
  {
    Assert.Equal(expected, CliSessionManager.BuildLoginArgs(cliTool));
  }

  [Fact]
  public void BuildLoginArgs_ParaGemini_SobeSessaoInterativaSemSubcomando()
  {
    Assert.Empty(CliSessionManager.BuildLoginArgs("gemini"));
  }

  [Fact]
  public void BuildLoginArgs_IgnoraCaixaDoNomeDaCli()
  {
    Assert.Equal(new[] { "auth", "login" }, CliSessionManager.BuildLoginArgs("Claude"));
  }

  [Fact]
  public void BuildLoginArgs_ParaCliDesconhecida_Falha()
  {
    Assert.Throws<ArgumentException>(() => CliSessionManager.BuildLoginArgs("ollama"));
  }
}
