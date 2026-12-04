using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
namespace PeopleBudget.Orchestrator.Application.Models.Mcp;

/// <summary>Tool anunciada pelo gateway. InputSchemaJson vem do handshake
/// tools/list do servidor de origem quando disponivel; nulo cai no schema
/// permissivo no endpoint.</summary>
public record McpGatewayToolDescriptor(
  string Name,
  string Description,
  string? InputSchemaJson);
