using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Application.Models.Rag;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

/// <summary>
/// Executa um prompt one-shot na LLM DEFAULT do usuario, roteando pelo canal
/// (<see cref="ELlmChannel"/>): chave de API (IChatClient) quando cadastrada, senao a
/// CLI do proprio provider default (nao mais "claude" fixo). Fonte unica usada pelos
/// fluxos de "Pergunte para a IA" e do Refinamento de ISSUE.
/// </summary>
public interface IPromptCompletion
{
  /// <summary>Canais efetivamente usados nesta requisicao, incluindo chamadas paralelas.</summary>
  IReadOnlyList<ELlmChannel> UsedChannels => Array.Empty<ELlmChannel>();

  /// <summary>Roda <paramref name="prompt"/> na LLM default de <paramref name="userIdOrEmail"/>.</summary>
  /// <param name="sessionTag">Tag da sessao (ex.: "knowledge-qa", "spec-assistant") — usada na CLI.</param>
  /// <param name="workingDirectory">CWD para a sessao de CLI.</param>
  /// <param name="prompt">Prompt ja montado pelo chamador.</param>
  /// <param name="userIdOrEmail">Id (Guid) ou email do usuario cuja LLM default sera usada.</param>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>Texto bruto do modelo (a limpeza/parse fica no chamador), ou null quando o
  /// canal e <see cref="ELlmChannel.None"/> (LLM nao pronta) ou a chamada falhou.</returns>
  /// <param name="restrictedScriptSession">Liga a sessao SCRIPT do modo `Base de dados`
  /// (RIC-229): tools de banco do <c>orchestrator</c> mais a trava contra executar o script
  /// gerado. Ferramenta que nao sabe restringir roda sem as tools — nunca sem a trava.
  /// So vale no canal CLI; no canal ApiKey nao ha processo filho para restringir.</param>
  Task<PromptCompletionResult> CompleteAsync(
    string sessionTag,
    string workingDirectory,
    string prompt,
    string? userIdOrEmail,
    CancellationToken ct = default,
    bool restrictedScriptSession = false);

  /// <summary>
  /// Variante com CONTINUIDADE de conversa: quando a CLI resolvida sabe retomar sessao e
  /// <paramref name="turn"/> traz uma sessao valida, roda apenas
  /// <see cref="PromptTurn.Continuation"/>; caso contrario roda
  /// <see cref="PromptTurn.Opening"/> inteiro. O chamador monta os dois e nao precisa
  /// saber qual CLI vai atender — o conhecimento de capacidade fica aqui.
  /// </summary>
  Task<PromptCompletionResult> CompleteAsync(
    string sessionTag,
    string workingDirectory,
    PromptTurn turn,
    string? userIdOrEmail,
    CancellationToken ct = default,
    bool restrictedScriptSession = false);
}
