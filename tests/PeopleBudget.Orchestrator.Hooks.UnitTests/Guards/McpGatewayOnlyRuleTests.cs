using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Guards;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Guards;

/// <summary>
/// Tool MCP so executa quando vem do gateway da API.
///
/// <para>Os nomes aqui sao os que cada CLI envia de fato. Medido em 04/10/2026: o Claude Code
/// chama a tool do gateway de <c>mcp__peoplebudget__orchestrator__product_db_find</c> e o
/// Copilot CLI de <c>peoplebudget-orchestrator__product_db_find</c>.</para>
/// </summary>
public class McpGatewayOnlyRuleTests
{
  private static readonly string[] CopilotServers = ["github-mcp-server", "githubiq", "meu-servidor"];

  [Theory]
  [InlineData("mcp__peoplebudget__orchestrator__product_db_find")]
  [InlineData("mcp__peoplebudget__drawio__open_drawio_xml")]
  [InlineData("MCP__PeopleBudget__linear__list_issues")]
  [InlineData("mcp_peoplebudget_orchestrator__product_db_find")]
  [InlineData("peoplebudget-orchestrator__product_db_find")]
  public void ToolDoGateway_Passa(string toolName)
    => Assert.Equal(EHookAction.Allow, McpGatewayOnlyRule.Evaluate(toolName, otherServers: CopilotServers).Action);

  [Theory]
  [InlineData("Bash")]
  [InlineData("Edit")]
  [InlineData("Read")]
  [InlineData("run_shell_command")]
  [InlineData("apply_patch")]
  [InlineData("view")]
  [InlineData("")]
  [InlineData(null)]
  public void FerramentaQueNaoEMcp_Passa(string? toolName)
    => Assert.Equal(EHookAction.Allow, McpGatewayOnlyRule.Evaluate(toolName, otherServers: CopilotServers).Action);

  /// <summary>Conector da conta, plugin e servidor pessoal: todos tem nome de servidor que nao
  /// e o do gateway, e todos ficam de fora.</summary>
  [Theory]
  [InlineData("mcp__claude_ai_Linear__save_comment", "claude_ai_Linear")]
  [InlineData("mcp__plugin_pdf-viewer_pdf__display_pdf", "plugin_pdf-viewer_pdf")]
  [InlineData("mcp__drawio__open_drawio_xml", "drawio")]
  [InlineData("mcp__orchestrator__product_db_find", "orchestrator")]
  public void ToolDeOutroServidor_NoFormatoDoClaudeEDoCodex_EBloqueada(string toolName, string servidor)
  {
    var decisao = McpGatewayOnlyRule.Evaluate(toolName, otherServers: CopilotServers);

    Assert.Equal(EHookAction.Block, decisao.Action);
    Assert.Contains(servidor, decisao.Message, StringComparison.Ordinal);
    Assert.Contains(toolName, decisao.Message, StringComparison.Ordinal);
  }

  [Fact]
  public void ToolDeOutroServidor_NoFormatoDoGemini_EBloqueada()
    => Assert.Equal(EHookAction.Block, McpGatewayOnlyRule.Evaluate("mcp_drawio_open_drawio_xml").Action);

  /// <summary>O Copilot nao poe prefixo de MCP no nome. A tool so e reconhecida pelos nomes dos
  /// servidores configurados na maquina.</summary>
  [Theory]
  [InlineData("github-mcp-server-get_file_contents", "github-mcp-server")]
  [InlineData("meu-servidor-consulta", "meu-servidor")]
  public void ToolDeOutroServidor_NoFormatoDoCopilot_EBloqueada(string toolName, string servidor)
  {
    var decisao = McpGatewayOnlyRule.Evaluate(toolName, otherServers: CopilotServers);

    Assert.Equal(EHookAction.Block, decisao.Action);
    Assert.Contains(servidor, decisao.Message, StringComparison.Ordinal);
  }

  /// <summary>Quando o harness informa o servidor no payload, vale o que ele informa - mesmo
  /// que o nome da tool nao diga nada.</summary>
  [Fact]
  public void ServidorInformadoPeloHarness_DecideSozinho()
  {
    Assert.Equal(EHookAction.Block, McpGatewayOnlyRule.Evaluate("open_drawio_xml", declaredServer: "drawio").Action);
    Assert.Equal(EHookAction.Allow, McpGatewayOnlyRule.Evaluate("orchestrator__x", declaredServer: "peoplebudget").Action);
  }

  /// <summary>As ferramentas de recurso recebem o servidor como argumento; ler recurso de
  /// servidor de fora tambem e usar MCP de fora.</summary>
  [Theory]
  [InlineData("ReadMcpResourceTool")]
  [InlineData("ListMcpResourcesTool")]
  public void RecursoDeOutroServidor_EBloqueado(string toolName)
  {
    Assert.Equal(EHookAction.Block, McpGatewayOnlyRule.Evaluate(toolName, resourceServer: "drawio").Action);
    Assert.Equal(EHookAction.Allow, McpGatewayOnlyRule.Evaluate(toolName, resourceServer: "peoplebudget").Action);
    Assert.Equal(EHookAction.Allow, McpGatewayOnlyRule.Evaluate(toolName).Action);
  }

  [Fact]
  public void MensagemDoPortal_SubstituiOFallback()
  {
    var decisao = McpGatewayOnlyRule.Evaluate(
      "mcp__drawio__open", blockTemplate: "fora do Portal: {{SERVER}} / {{TOOL}}");

    Assert.Equal("fora do Portal: drawio / mcp__drawio__open", decisao.Message);
  }
}
