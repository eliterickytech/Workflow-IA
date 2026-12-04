using PeopleBudget.Orchestrator.Application.Models.Approval;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Approval;

/// <summary>
/// Servico unico de aprovacao (plan.md sec.12): ponto de convergencia dos gates STEP-level e
/// TOOL-level e dos adapters de CLI. <see cref="RequestAsync"/> aplica a policy e, quando escala
/// para humano, bloqueia ate a decisao ou o deadline. Fail-closed: timeout/erro sempre viram Deny.
/// As demais operacoes servem o controller HTTP local e a UI (decidir, listar pendentes, consultar).
/// </summary>
public interface IApprovalService
{
  /// <summary>
  /// Cria a solicitacao, aplica a policy e, se necessario, bloqueia ate decisao humana ou deadline.
  /// Ordem: policy Deny &gt; policy Allow &gt; gate humano (Ask/sem regra) com deadline. Fail-closed.
  /// </summary>
  Task<ApprovalDecision> RequestAsync(ApprovalRequest request, CancellationToken ct);

  /// <summary>
  /// Registra a decisao humana de uma solicitacao pendente e libera o waiter correspondente.
  /// Retorna false quando nao ha solicitacao pendente para o id (ja resolvida por timeout/decisao).
  /// </summary>
  Task<bool> SubmitDecisionAsync(
    Guid requestId,
    EApprovalDecisionKind decision,
    string? reason,
    IReadOnlyDictionary<string, object?>? modifiedInput,
    CancellationToken ct);

  /// <summary>Lista as solicitacoes ainda pendentes de decisao (para a UI).</summary>
  Task<IReadOnlyList<ApprovalRequest>> ListPendingAsync(CancellationToken ct);

  /// <summary>Consulta uma solicitacao por id (poll de status).</summary>
  Task<ApprovalRequest?> GetAsync(Guid requestId, CancellationToken ct);
}

/// <summary>
/// Policy deterministica: espelha as allow/deny lists das CLIs de forma centralizada. Retorna
/// <see cref="EApprovalPolicyOutcome.Allow"/>/<see cref="EApprovalPolicyOutcome.Deny"/> quando ha
/// regra, ou <see cref="EApprovalPolicyOutcome.Ask"/> para escalar ao gate humano.
/// </summary>
public interface IApprovalPolicy
{
  EApprovalPolicyOutcome Evaluate(ApprovalRequest request);
}

/// <summary>
/// Persistencia das solicitacoes/decisoes (colecao <c>approval_requests</c>). A coordenacao do
/// waiter (rendezvous em memoria) fica no <see cref="IApprovalWaiterRegistry"/>; aqui so persiste,
/// para que uma pendente sobreviva a restart e possa ser re-hidratada na UI.
/// </summary>
public interface IApprovalStore
{
  Task SaveAsync(ApprovalRequest request, CancellationToken ct);

  Task<ApprovalRequest?> GetAsync(Guid requestId, CancellationToken ct);

  Task ResolveAsync(ApprovalDecision decision, CancellationToken ct);

  Task<IReadOnlyList<ApprovalRequest>> ListPendingAsync(CancellationToken ct);
}

/// <summary>
/// Rendezvous em memoria (process-global) entre quem AGUARDA (<see cref="IApprovalService.RequestAsync"/>)
/// e quem DECIDE (controller/UI via <see cref="IApprovalService.SubmitDecisionAsync"/>). O timeout do
/// waiter e atomico com a conclusao humana: quem vencer primeiro define a decisao (fail-closed).
/// </summary>
public interface IApprovalWaiterRegistry
{
  /// <summary>Aguarda a decisao da solicitacao ate o deadline. Retorna null no timeout/cancelamento.</summary>
  Task<ApprovalDecision?> WaitAsync(Guid requestId, TimeSpan timeout, CancellationToken ct);

  /// <summary>Conclui o waiter pendente com a decisao. Retorna false quando nao ha waiter ativo.</summary>
  bool TryComplete(ApprovalDecision decision);
}
