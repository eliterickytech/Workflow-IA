using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.User;

/// <summary>
/// Regra unica de decisao do canal de execucao de uma LLM (chave de API vs CLI).
/// Fonte de verdade compartilhada: o vinculo (`UserLlmProviderRef`) e o DTO de
/// prontidao delegam aqui, para a precedencia nao divergir entre dominio e telas.
/// Precedencia: chave de API primeiro; senao a CLI quando instalada e autenticada;
/// senao nenhum canal.
/// </summary>
public static class LlmChannelPolicy
{
  /// <summary>Resolve o canal a partir dos tres sinais de prontidao.</summary>
  /// <param name="hasApiKey">Ha chave de API cadastrada para o provider.</param>
  /// <param name="cliInstalled">A CLI do provider esta instalada no host.</param>
  /// <param name="cliAuthenticated">Sessao da CLI verificada como autenticada (true),
  /// nao-autenticada (false) ou nao verificavel (null).</param>
  /// <returns>O canal utilizavel, ou <see cref="ELlmChannel.None"/>.</returns>
  public static ELlmChannel Resolve(bool hasApiKey, bool cliInstalled, bool? cliAuthenticated)
    => hasApiKey ? ELlmChannel.ApiKey
     : cliInstalled && cliAuthenticated == true ? ELlmChannel.Cli
     : ELlmChannel.None;
}
