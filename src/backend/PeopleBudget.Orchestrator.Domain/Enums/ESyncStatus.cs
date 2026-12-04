namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>Status de um processo da Sincronizacao do Ambiente (RIC-197, spec do
/// modulo docs/modulos/sincronizacao-ambiente). <see cref="Running"/> e PERSISTIDO
/// para detectar sync que morreu no meio.</summary>
public enum ESyncStatus
{
  Pending = 0,
  Running = 1,
  Completed = 2,
  Failed = 3,
  Skipped = 4,
}
