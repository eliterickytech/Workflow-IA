namespace PeopleBudget.Orchestrator.Shared.Hooks;

/// <summary>
/// Corpo do POST /api/hook-events (global, sessao livre) e do POST
/// /api/executions/{id}/hook-events. ExecutionId opcional — quando presente, o
/// evento fica associado aquela execucao.
///
/// Compartilhado entre a API (server) e o ma-hooks (client) — fonte unica do
/// contrato de telemetria de hooks (RIC-51 / HOOKS-2).
/// </summary>
public record RecordHookEventGlobalRequest(
  string HookName,
  string Status,
  string? Output = null,
  string? Error = null,
  DateTime? StartedAt = null,
  DateTime? CompletedAt = null,
  string? SessionId = null,
  string? ExecutionId = null);
