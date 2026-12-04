using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Guards;

/// <summary>
/// Regra: tool MCP so executa quando vem do gateway da API.
///
/// <para>O catalogo de MCP mora no Portal e chega ao harness por uma entrada so, a ponte para
/// o <c>/mcp</c> da API. Mas cada CLI tambem carrega o que estiver na configuracao pessoal de
/// quem a abriu - conectores da conta, plugins, servidores do usuario - e nada impedia o
/// agente de chamar um servidor que o Portal nao conhece, com credencial que o Portal nao
/// gerencia e sem registro nenhum.</para>
///
/// <para>O nome da tool carrega o servidor, e cada harness escreve do seu jeito:
/// <c>mcp__servidor__tool</c> (Claude Code e Codex), <c>mcp_servidor_tool</c> (Gemini) e
/// <c>servidor-tool</c> (Copilot). Para o Copilot nao ha prefixo que separe MCP das
/// ferramentas dele, entao a regra recebe os nomes dos outros servidores configurados na
/// maquina. Quando o harness informa o servidor no payload, vale o que ele informa.</para>
///
/// PURA: nomes -> HookDecision.
/// </summary>
public static partial class McpGatewayOnlyRule
{
  /// <summary>Nome da entrada do gateway na configuracao de MCP de todo harness.</summary>
  public const string GatewayEntry = "peoplebudget";

  /// <summary>Fallback embutido do template (guardrail nunca fica mudo).</summary>
  public const string DefaultBlockTemplate =
    "[mcp_gateway_only] Bloqueado: a tool '{{TOOL}}' e do servidor MCP '{{SERVER}}', que nao vem do Portal.\n" +
    "MCP so pelo gateway da API: use as tools do servidor '" + GatewayEntry + "' " +
    "(mcp__" + GatewayEntry + "__{servidor}__{tool}).\n" +
    "Se a integracao que voce precisa nao aparece la, ela precisa ser ativada no Portal, em Servidores MCP.";

  /// <summary>Ferramentas do Claude Code que leem recurso de um servidor MCP informado no
  /// argumento, e nao no nome.</summary>
  private static readonly string[] ResourceTools = ["ListMcpResourcesTool", "ReadMcpResourceTool"];

  [GeneratedRegex(@"^mcp__(?<server>.+?)__", RegexOptions.IgnoreCase)]
  private static partial Regex DoubleUnderscoreRegex();

  [GeneratedRegex(@"^mcp_(?<rest>[^_].*)$", RegexOptions.IgnoreCase)]
  private static partial Regex SingleUnderscoreRegex();

  /// <summary>Decide a tool call.</summary>
  /// <param name="toolName">Nome da tool como o harness a enviou.</param>
  /// <param name="declaredServer">Servidor MCP informado pelo harness no payload, quando ha.</param>
  /// <param name="resourceServer">Servidor pedido nas ferramentas de recurso MCP, quando ha.</param>
  /// <param name="otherServers">Outros servidores MCP configurados na maquina, por nome.</param>
  /// <param name="blockTemplate">Mensagem de bloqueio; nulo usa o fallback embutido.</param>
  public static HookDecision Evaluate(
    string? toolName,
    string? declaredServer = null,
    string? resourceServer = null,
    IReadOnlyCollection<string>? otherServers = null,
    string? blockTemplate = null)
  {
    var foreign = ForeignServer(toolName, declaredServer, resourceServer, otherServers);
    if (foreign is null)
      return HookDecision.Allow();

    return HookDecision.Block(TemplateText.Substitute(
      string.IsNullOrWhiteSpace(blockTemplate) ? DefaultBlockTemplate : blockTemplate,
      ("TOOL", toolName ?? string.Empty),
      ("SERVER", foreign)));
  }

  /// <summary>Servidor MCP de fora do gateway a que a tool pertence, ou nulo quando a tool nao
  /// e MCP ou e do gateway.</summary>
  /// <param name="toolName">Nome da tool como o harness a enviou.</param>
  /// <param name="declaredServer">Servidor MCP informado pelo harness no payload, quando ha.</param>
  /// <param name="resourceServer">Servidor pedido nas ferramentas de recurso MCP, quando ha.</param>
  /// <param name="otherServers">Outros servidores MCP configurados na maquina, por nome.</param>
  public static string? ForeignServer(
    string? toolName,
    string? declaredServer,
    string? resourceServer,
    IReadOnlyCollection<string>? otherServers)
  {
    if (!string.IsNullOrWhiteSpace(declaredServer))
      return IsGateway(declaredServer) ? null : declaredServer.Trim();

    if (string.IsNullOrWhiteSpace(toolName))
      return null;

    var name = toolName.Trim();

    if (ResourceTools.Contains(name, StringComparer.OrdinalIgnoreCase))
      return string.IsNullOrWhiteSpace(resourceServer) || IsGateway(resourceServer) ? null : resourceServer.Trim();

    var doubleUnderscore = DoubleUnderscoreRegex().Match(name);
    if (doubleUnderscore.Success)
    {
      var server = doubleUnderscore.Groups["server"].Value;
      return IsGateway(server) ? null : server;
    }

    var singleUnderscore = SingleUnderscoreRegex().Match(name);
    if (singleUnderscore.Success)
    {
      var rest = singleUnderscore.Groups["rest"].Value;
      return rest.StartsWith(GatewayEntry + "_", StringComparison.OrdinalIgnoreCase) ? null : rest;
    }

    return otherServers?
      .Where(server => !string.IsNullOrWhiteSpace(server) && !IsGateway(server))
      .FirstOrDefault(server => name.StartsWith(server + "-", StringComparison.OrdinalIgnoreCase));
  }

  private static bool IsGateway(string server)
    => string.Equals(server.Trim(), GatewayEntry, StringComparison.OrdinalIgnoreCase);
}
