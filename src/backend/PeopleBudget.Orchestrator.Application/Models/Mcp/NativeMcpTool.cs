using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
namespace PeopleBudget.Orchestrator.Application.Models.Mcp;

/// <summary>Tool do PROPRIO orquestrador, servida em processo.</summary>
/// <param name="Name">Nome da tool.</param>
/// <param name="Description">O que a tool faz, como o modelo a le.</param>
/// <param name="InputSchemaJson">JSON Schema dos argumentos.</param>
/// <param name="Requires">Capacidades que o projeto precisa ter para receber a tool; nulo ou
/// vazio quando ela serve a qualquer projeto.</param>
public record NativeMcpTool(
  string Name,
  string Description,
  string InputSchemaJson,
  IReadOnlyList<string>? Requires = null,
  string? ConnectorKey = null);
