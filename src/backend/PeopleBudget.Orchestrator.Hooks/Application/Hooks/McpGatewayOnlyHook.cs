using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Guards;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>PreToolUse em toda ferramenta - delega a regra pura McpGatewayOnlyRule.</summary>
public sealed class McpGatewayOnlyHook(IMessageTemplates templates, Func<IReadOnlyCollection<string>> otherServers) : IHook
{
  public string Name => "mcp_gateway_only";

  public HookDecision Execute(HookPayload payload)
    => McpGatewayOnlyRule.Evaluate(
      payload.ToolName,
      payload.McpServerName,
      ResourceServer(payload.ToolInputJson),
      otherServers(),
      templates.Load(Name, "block-foreign"));

  /// <summary>Servidor pedido nas ferramentas de recurso MCP, que o recebem como argumento.</summary>
  /// <param name="toolInputJson">Argumentos da ferramenta, em JSON.</param>
  private static string? ResourceServer(string? toolInputJson)
  {
    if (string.IsNullOrWhiteSpace(toolInputJson))
      return null;

    try
    {
      return JsonNode.Parse(toolInputJson) is JsonObject input
             && input["server"] is JsonValue server
             && server.TryGetValue<string>(out var name)
        ? name
        : null;
    }
    catch (System.Text.Json.JsonException)
    {
      return null;
    }
  }
}
