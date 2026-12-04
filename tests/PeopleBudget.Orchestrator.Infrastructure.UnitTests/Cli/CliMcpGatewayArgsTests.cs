using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// Os argumentos de MCP chegam ao argv das QUATRO CLIs, em todo caminho de disparo.
///
/// <para>Codex e Copilot ignoravam os argumentos extras: so claude e gemini os recebiam. A
/// restricao de MCP montada para eles nao chegaria ao processo, e a execucao seguiria com os
/// servidores pessoais de quem roda a API.</para>
/// </summary>
public class CliMcpGatewayArgsTests
{
  private static readonly string[] Mcp = ["--marca-mcp", "valor"];

  [Theory]
  [InlineData("claude")]
  [InlineData("codex")]
  [InlineData("copilot")]
  [InlineData("gemini")]
  public void DisparoDireto_LevaOsArgumentosDeMcp(string cliTool)
  {
    var args = CliSessionManager.BuildDirectArgs(cliTool, "prompt", Mcp);

    Assert.Contains("--marca-mcp", args);
    Assert.Contains("valor", args);
  }

  [Theory]
  [InlineData("claude")]
  [InlineData("codex")]
  [InlineData("copilot")]
  public void DisparoPorStdin_LevaOsArgumentosDeMcp(string cliTool)
    => Assert.Contains("--marca-mcp", CliSessionManager.BuildStdinArgs(cliTool, null, Mcp));

  [Theory]
  [InlineData("claude")]
  [InlineData("copilot")]
  public void Retomada_LevaOsArgumentosDeMcp(string cliTool)
  {
    var args = CliSessionManager.BuildResumeArgs(
      cliTool, "prompt", new CliConversation(Guid.NewGuid(), IsNew: true), Mcp);

    Assert.Contains("--marca-mcp", args);
  }

  /// <summary>No claude o prompt vem depois de <c>--</c> e tem que continuar por ultimo: um
  /// argumento depois dele seria lido como texto do prompt.</summary>
  [Fact]
  public void Claude_PromptContinuaPorUltimo()
  {
    var args = CliSessionManager.BuildDirectArgs("claude", "meu prompt", Mcp);

    Assert.Equal("meu prompt", args[^1]);
    Assert.Equal("--", args[^2]);
  }

  /// <summary>No codex por stdin o <c>-</c> que manda ler o prompt da entrada fica por ultimo.</summary>
  [Fact]
  public void CodexPorStdin_MarcadorDeEntradaContinuaPorUltimo()
    => Assert.Equal("-", CliSessionManager.BuildStdinArgs("codex", null, Mcp)[^1]);
}
