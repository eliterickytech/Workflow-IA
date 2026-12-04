using PeopleBudget.Orchestrator.Domain.Aggregates.Activity;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// Unico lugar que decide QUAIS campos da execucao alimentam a denormalizacao
/// <c>Activity.LastExecution*</c> (a lista de atividades le dela, nao da execucao).
///
/// Existia como copia em quatro handlers e um deles esqueceu de chamar, o que
/// congelava a atividade em <c>AwaitingApproval</c> enquanto a execucao ja
/// estava <c>Rejected</c> — cada tela mostrava um status diferente (RIC-118).
/// Toda transicao de estado de execucao passa por aqui.
/// </summary>
public static class ActivityExecutionProjection
{
  /// <summary>
  /// Reflete o estado da execucao na atividade. Nao persiste: quem ja tem o
  /// agregado em maos controla o proprio save.
  /// </summary>
  public static void Apply(Activity activity, WorkflowExecution execution)
  {
    ArgumentNullException.ThrowIfNull(activity);
    ArgumentNullException.ThrowIfNull(execution);

    activity.RegisterExecution(
      execution.Id,
      execution.Status,
      execution.StartedAt,
      execution.CompletedAt,
      ResolveExecutedBy(execution));
  }

  private static Guid? ResolveExecutedBy(WorkflowExecution execution) =>
    Guid.TryParse(execution.OwnerUserId, out var executedBy) ? executedBy : null;
}
