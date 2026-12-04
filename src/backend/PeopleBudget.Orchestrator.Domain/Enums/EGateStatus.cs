namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// Estado de um <see cref="Aggregates.Execution.ExecutionGate"/>: ponto de
/// pausa do workflow onde o agente espera uma decisao humana via Portal Admin.
/// </summary>
public enum EGateStatus
{
  /// <summary>Aguardando decisao do operador.</summary>
  Pending = 0,
  /// <summary>Operador decidiu (verdict preenchido).</summary>
  Decided = 1,
  /// <summary>Workflow cancelou o gate antes da decisao (ex.: execucao falhou).</summary>
  Cancelled = 2,
  /// <summary>Timeout do hook expirou sem decisao.</summary>
  TimedOut = 3,
}
