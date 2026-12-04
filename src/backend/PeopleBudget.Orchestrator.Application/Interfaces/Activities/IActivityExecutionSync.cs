using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Activities;

/// <summary>
/// Reflete o estado de uma execucao na denormalizacao <c>Activity.LastExecution*</c>,
/// carregando e persistindo a atividade. Para quem so tem a execucao em maos;
/// quem ja carregou o agregado usa <c>ActivityExecutionProjection.Apply</c> direto.
/// </summary>
public interface IActivityExecutionSync
{
  /// <summary>
  /// Sincroniza a atividade dona da execucao. No-op quando a execucao nao tem
  /// <c>ActivityId</c> (execucao avulsa) ou quando a atividade nao existe mais.
  /// </summary>
  Task SyncAsync(WorkflowExecution execution, CancellationToken ct = default);
}
