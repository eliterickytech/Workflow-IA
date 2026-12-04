namespace PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

/// <summary>
/// Porta de telemetria de hooks (RIC-51/HOOKS-2). Implementacao na Infrastructure
/// (POST na API do orquestrador). Contrato: NUNCA lancar — falha silenciosa.
/// </summary>
public interface ITelemetrySink
{
  /// <param name="status">"ok" | "warn" | "block".</param>
  /// <param name="sessionId">Sessao vinda do payload do CLI (qualquer provider);
  /// null cai no fallback do ambiente/execucao ativa.</param>
  void Record(string hookName, string status, string? output, string? error,
    DateTimeOffset startedAt, string? sessionId = null);
}
