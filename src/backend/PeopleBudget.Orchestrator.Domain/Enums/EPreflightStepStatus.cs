namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>Estado de um passo do preflight reportado ao usuario (log textual +
/// barra de progressao via SignalR).</summary>
public enum EPreflightStepStatus
{
  Pending = 0,
  Running = 1,
  Ok = 2,
  Failed = 3,

  /// <summary>Nao verificavel (ex.: credencial fora do alcance); nunca bloqueia o gate.</summary>
  Unknown = 4
}
