using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Events;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

/// <summary>
/// posse da execucao pelo worker — uma face do <see cref="WorkflowExecution"/>.
///
/// <para>Particao por EIXO, nao extracao de entidade: os campos continuam no aggregate porque
/// sao gravados PLANOS no documento do Mongo (<c>stepRuns</c>, <c>loopIterations</c>,
/// <c>totalCostUsd</c>...). Mover esse estado para entidades internas aninharia o BSON e
/// tornaria ilegiveis as execucoes ja gravadas — custo alto para um ganho que ninguem
/// pediu. O que se ganha aqui e navegacao: cada eixo em um arquivo, sem tocar em
/// serializacao nem no contrato publico.</para>
/// </summary>
public partial class WorkflowExecution
{
  /// <summary>
  /// Assume a posse da execucao enfileirada. Retorna false quando ela nao esta mais disponivel —
  /// a decisao real de exclusividade e do banco, na escrita condicional; este metodo protege o
  /// agregado de transicao invalida quando reidratado.
  ///
  /// <para>Na PRIMEIRA posse o inicio conta da reivindicacao — tempo de fila nao e tempo de
  /// trabalho. Ao RETOMAR, o inicio e preservado (RIC-227, Frente 6): a execucao volta a fila
  /// a cada gate aprovado, e reescrever o inicio a cada retomada fazia a duracao exibida ser
  /// so a do ultimo trecho. Uma execucao que rodou das 13:33 as 17:36 aparecia como
  /// "17 min".</para>
  /// </summary>
  public bool TryClaim(string owner, DateTime at)
  {
    if (string.IsNullOrWhiteSpace(owner))
      throw new ArgumentException("Owner obrigatorio.", nameof(owner));
    if (!IsQueued) return false;

    Status = EExecutionStatus.Running;
    ClaimedBy = owner.Trim();
    ClaimedAt = at.ToUniversalTime();
    ClaimHeartbeatAt = ClaimedAt;

    if (!HasRunBefore)
      StartedAt = ClaimedAt.Value;

    AddDomainEvent(new WorkflowStartedEvent(WorkflowId, Id, Activity));
    return true;
  }

  /// <summary>Renova o sinal de vida do dono enquanto a execucao roda.</summary>
  public void Heartbeat(DateTime at) => ClaimHeartbeatAt = at.ToUniversalTime();

  /// <summary>
  /// A posse venceu: o dono nao da sinal de vida ha mais que <paramref name="maxSilence"/>.
  /// Espera legitima (gate HITL) NAO conta — ela nao tem dono trabalhando e nao pode ser
  /// confundida com abandono (RIC-119, risco R-03).
  /// </summary>
  public bool IsClaimExpired(DateTime now, TimeSpan maxSilence)
    => Status == EExecutionStatus.Running
    && (Driver == EExecutionDriver.Worker || Driver == EExecutionDriver.LocalWorker)
    && ClaimHeartbeatAt.HasValue
    && now.ToUniversalTime() - ClaimHeartbeatAt.Value > maxSilence;

  /// <summary>
  /// Encerra a execucao cujo dono morreu. NAO retoma: nao ha como saber se a etapa aplicou efeito
  /// externo antes de morrer, e repetir commit/push/PR custa mais caro que pedir uma reexecucao.
  /// </summary>
  public void FailByInterruption(string reason, DateTime endedAt)
  {
    Status = EExecutionStatus.Failed;
    FailureKind = EExecutionFailureKind.Interrupted;
    FailureReason = reason;
    CompletedAt = endedAt.ToUniversalTime();
    ClaimedBy = null;
    ClaimHeartbeatAt = null;
    CloseOpenStepRuns(CompletedAt.Value, markFailed: true);

    AddDomainEvent(new WorkflowCompletedEvent(
      Id, $"Failed: {reason}", TotalCostUsd, ProjectId, OwnerUserId, Activity));
  }

  /// <summary>
  /// Solta a posse. Deixar dono e heartbeat velhos numa execucao que voltou a andar a tornaria
  /// elegivel para readocao — o worker a encerraria como interrompida enquanto ela ainda roda.
  /// </summary>
  private void ReleaseClaim()
  {
    ClaimedBy = null;
    ClaimedAt = null;
    ClaimHeartbeatAt = null;
  }
}
