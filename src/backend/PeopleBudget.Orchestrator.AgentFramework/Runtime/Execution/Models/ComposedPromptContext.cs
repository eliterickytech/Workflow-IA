using Microsoft.Extensions.AI;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;

/// <summary>
/// Contexto composto do agente que viaja no AgentExecutionRequest (RIC-61 I7,
/// substitui o BuiltPromptContext achatado): instructions de system + mensagens
/// nativas M.E.AI. O renderer decide o formato por transporte — API envia o
/// schema nativo; CLI textualiza via CliPromptRenderer.
/// </summary>
public record ComposedPromptContext(
  string Instructions,
  IReadOnlyList<ChatMessage> Messages,
  int EstimatedTokens)
{
  /// <summary>Conveniencia para chamadas one-shot (ex.: consolidacao de group
  /// chat, testes): uma unica mensagem de user.</summary>
  public static ComposedPromptContext FromFlat(string instructions, string userPrompt, int estimatedTokens)
    => new(
      instructions,
      new List<ChatMessage> { new(ChatRole.User, userPrompt) },
      estimatedTokens);
}
