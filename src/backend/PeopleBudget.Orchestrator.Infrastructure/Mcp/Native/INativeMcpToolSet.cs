using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

/// <summary>
/// Conjunto coeso de tools PROPRIAS do orquestrador, servidas em processo (RIC-228).
/// Cada conjunto declara o proprio catalogo — nome, descricao e JSON Schema, todos
/// conhecidos em tempo de compilacao — e sabe executar as tools que declara; o
/// <see cref="NativeOrchestratorMcpToolHost"/> compoe os conjuntos num host unico.
///
/// E aqui que mora a fonte unica de "tool propria". Antes da RIC-228 havia DUAS
/// deteccoes concorrentes: o gateway MCP reconhecia o servidor proprio pelo marcador
/// no comando do catalogo, e o provider de tools do agente reconhecia
/// <c>orchestrator-database</c> e <c>workflow-api</c> comparando o NOME por string.
/// Consequencia: essas duas tools ficavam de fora do caminho em processo e, quando
/// chamadas pelo gateway, desciam para o transporte de terceiros e falhavam com
/// "has no command configured". Com um conjunto so, os dois consumidores enxergam
/// exatamente as mesmas tools.
/// </summary>
public interface INativeMcpToolSet
{
  /// <summary>Tools declaradas por este conjunto.</summary>
  IReadOnlyList<NativeMcpTool> Tools { get; }

  /// <summary>True quando a tool pertence a este conjunto.</summary>
  bool Handles(string toolName);

  /// <summary>Executa a tool e devolve a saida ja serializada.</summary>
  Task<string> InvokeAsync(
    string toolName,
    IReadOnlyDictionary<string, object> arguments,
    CancellationToken ct = default);
}
