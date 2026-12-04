using System.Collections.Concurrent;
using PeopleBudget.Orchestrator.Application.Models.Cli;
namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>
/// Converte o consumo ACUMULADO da sessao em consumo da invocacao.
///
/// <para>O copilot so reporta o total da sessao: medido em 29/10/2026, a segunda invocacao de uma
/// sessao retomada (<c>--resume</c>) reportou <c>requests.count</c> 2 e os tokens das duas somados.
/// Gravar esse numero em cada step contaria a conversa inteira de novo a cada turno.</para>
///
/// <para>Guarda o ultimo total visto por conversa e devolve a diferenca. Sessao nova nao tem o que
/// descontar. Sessao retomada sem total anterior conhecido (o processo reiniciou entre os turnos)
/// devolve nulo: e melhor o chamador estimar do que gravar a sessao inteira como se fosse o turno.</para>
/// </summary>
public sealed class CliSessionUsageLedger
{
  private readonly ConcurrentDictionary<Guid, CliUsage> _lastTotals = new();

  /// <summary>Consumo desta invocacao.</summary>
  /// <param name="conversation">Conversa retomada, ou nulo quando a CLI abriu sessao propria.</param>
  /// <param name="usage">Consumo lido da saida.</param>
  /// <param name="isSessionTotal">O consumo lido e o acumulado da sessao.</param>
  public CliUsage? Measure(CliConversation? conversation, CliUsage? usage, bool isSessionTotal)
  {
    if (usage is null || !isSessionTotal || conversation is null)
      return usage;

    _lastTotals.TryGetValue(conversation.Id, out var previous);
    _lastTotals[conversation.Id] = usage;

    if (conversation.IsNew)
      return usage;

    return previous is null ? null : Subtract(usage, previous);
  }

  /// <summary>
  /// Diferenca campo a campo. Total menor que o anterior significa sessao recriada com o mesmo id:
  /// o total atual ja e so desta invocacao.
  /// </summary>
  internal static CliUsage Subtract(CliUsage current, CliUsage previous)
  {
    if (current.TotalTokens < previous.TotalTokens)
      return current;

    return new CliUsage(
      Math.Max(0, current.InputTokens - previous.InputTokens),
      Math.Max(0, current.OutputTokens - previous.OutputTokens),
      Math.Max(0, current.CacheReadTokens - previous.CacheReadTokens),
      Math.Max(0, current.CacheCreationTokens - previous.CacheCreationTokens),
      Math.Max(0m, current.CostUsd - previous.CostUsd),
      current.Turns is { } turns ? Math.Max(0, turns - (previous.Turns ?? 0)) : null,
      current.ApiDurationMs is { } duration ? Math.Max(0, duration - (previous.ApiDurationMs ?? 0)) : null);
  }
}
