using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

/// <summary>Checklist obrigatorio da execucao (colecao <c>execution_checklists</c>, <c>_id</c> = execucao).</summary>
public interface IExecutionChecklistRepository
{
  /// <summary>Checklist da execucao; null quando ainda nao foi montado.</summary>
  Task<ExecutionChecklist?> GetByExecutionAsync(Guid executionId, CancellationToken ct = default);

  /// <summary>Insere o checklist novo. False quando outro processo ja inseriu o da mesma execucao.</summary>
  Task<bool> TryAddAsync(ExecutionChecklist checklist, CancellationToken ct = default);

  /// <summary>Grava sobre a versao lida (<paramref name="expectedVersion"/>). False quando outra
  /// gravacao chegou antes: quem chamou rele e reaplica.</summary>
  Task<bool> TryReplaceAsync(ExecutionChecklist checklist, int expectedVersion, CancellationToken ct = default);
}
