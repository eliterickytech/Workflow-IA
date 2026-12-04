using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Integrations;

/// <summary>Desfecho do comentario de entrega no tracker.</summary>
public enum EDeliveryTrackerOutcome
{
  /// <summary>Nada a comentar: execucao nao concluida, sem ISSUE, sem dono ou sem PR emitido.</summary>
  Skipped = 0,
  /// <summary>A ISSUE ja tem comentario que cita todos os PRs (do agente ou de execucao anterior).</summary>
  AlreadyCommented = 1,
  /// <summary>Comentario de entrega criado.</summary>
  Created = 2,
  /// <summary>Comentario de entrega anterior do workflow atualizado com os PRs que faltavam.</summary>
  Updated = 3,
  /// <summary>Tracker indisponivel ou recusou a escrita.</summary>
  Failed = 4,
}

/// <summary>Resultado do comentario de entrega.</summary>
/// <param name="Outcome">Desfecho.</param>
/// <param name="Detail">Detalhe legivel (vai para a acao registrada na execucao).</param>
/// <param name="CommentId">Comentario criado, atualizado ou encontrado, quando houver.</param>
/// <param name="PullRequestUrls">PRs considerados.</param>
public sealed record DeliveryTrackerPublication(
  EDeliveryTrackerOutcome Outcome,
  string Detail,
  string? CommentId = null,
  IReadOnlyList<string>? PullRequestUrls = null);

/// <summary>
/// Comentario de entrega na ISSUE ao fim do workflow conduzido pelo Portal (MAF): resumo e o link de
/// cada PR que os implementadores emitiram no campo estruturado <c>prs</c>. Deterministico e
/// idempotente: nao comenta quando a ISSUE ja cita todos os PRs e, em reexecucao, atualiza o proprio
/// comentario em vez de criar outro. A credencial e a do dono da execucao, lida do banco.
/// </summary>
public interface IDeliveryTrackerPublisher
{
  /// <summary>Publica (ou confirma) a entrega ao fim das etapas, antes de conferir o checklist final.</summary>
  /// <param name="execution">Execucao finalizando ou concluida.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task<DeliveryTrackerPublication> PublishAsync(WorkflowExecution execution, CancellationToken ct = default);
}
