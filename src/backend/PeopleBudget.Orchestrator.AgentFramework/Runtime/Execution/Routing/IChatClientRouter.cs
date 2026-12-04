using Microsoft.Extensions.AI;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Routing;

/// <summary>Rota resolvida para um step: o IChatClient pronto para uso +
/// metadados para o backend decidir tools e telemetria.</summary>
public sealed record ResolvedChatClientRoute(
  IChatClient Client,
  string RouteName,
  bool IsCli,
  string? CliToolName = null);

/// <summary>
/// Unico ponto do sistema que decide COMO um agente executa: CLI embrulhada
/// em CliChatClient (flat-rate, default) ou API com apiKey (OpenAI-compat /
/// Azure). Tudo acima disto e 100% MAF e nao conhece a rota.
/// </summary>
public interface IChatClientRouter
{
  Task<ResolvedChatClientRoute> ResolveAsync(AgentExecutionRequest request, CancellationToken ct = default);
}
