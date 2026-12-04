using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Events;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

/// <summary>
/// transicoes de status ate o estado terminal — uma face do <see cref="WorkflowExecution"/>.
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
  public void Resume()
  {
    Status = EExecutionStatus.Running;
    FailureReason = null;
    CompletedAt = null;
    ReleaseClaim();
  }

  /// <summary>
  /// Devolve a execucao para a FILA, para que o worker a reivindique e retome do ultimo step
  /// concluido. E o caminho de quem aprova um gate: aprovar nao executa nada, apenas libera a
  /// execucao para continuar (RIC-119).
  ///
  /// Sem isto, aprovar retomava o workflow DENTRO do request HTTP — metade do fluxo teria saido
  /// do request e a outra metade teria ficado.
  /// </summary>
  public void RequeueForWorker(string? targetMachineName = null)
  {
    if (HumanHandoffsRequired && PendingHumanHandoff is not null) return;
    Status = EExecutionStatus.Pending;
    if (Driver != EExecutionDriver.LocalWorker)
    {
      Driver = string.IsNullOrWhiteSpace(targetMachineName) ? EExecutionDriver.Worker : EExecutionDriver.LocalWorker;
      TargetMachineName = targetMachineName?.Trim().ToUpperInvariant();
      TargetProcessUser = string.IsNullOrWhiteSpace(targetMachineName) ? null : $"{Environment.UserDomainName}\\{Environment.UserName}".ToUpperInvariant();
    }
    FailureReason = null;
    FailureKind = EExecutionFailureKind.None;
    CompletedAt = null;
    QueuedAt ??= DateTime.UtcNow;
    ReleaseClaim();
  }

  /// <summary>
  /// Execucao conduzida pela sessao do harness: comeca em andamento no momento em que a sessao
  /// assume a ISSUE. O registro de tracking nasce pendente porque, nos outros caminhos, quem o pega
  /// e o worker; aqui ninguem vai pega-lo, e pendente para sempre faria a tela dizer "na fila".
  /// </summary>
  public void StartByExternalCli()
  {
    if (Driver != EExecutionDriver.ExternalCli)
      throw new InvalidOperationException("So execucao conduzida pela CLI comeca por aqui.");
    Status = EExecutionStatus.Running;
    CompletedAt = null;
  }

  public void Complete()
  {
    if (Status == EExecutionStatus.Rejected)
      return;

    ValidateCompletion();
    Status = EExecutionStatus.Completed;
    CompletedAt = DateTime.UtcNow;
    CloseOpenStepRuns(CompletedAt.Value);

    AddDomainEvent(new WorkflowCompletedEvent(
      Id, Status.ToString(), TotalCostUsd, ProjectId, OwnerUserId, Activity));
  }

  /// <summary>
  /// Versao hook-driven: aceita endedAt explicito + verdict opcional.
  /// </summary>
  public void Complete(DateTime endedAt, string? finalVerdict)
  {
    if (Status == EExecutionStatus.Rejected)
      return;

    ValidateCompletion(finalVerdict);
    Status = EExecutionStatus.Completed;
    CompletedAt = endedAt.ToUniversalTime();
    CloseOpenStepRuns(CompletedAt.Value);

    AddDomainEvent(new WorkflowCompletedEvent(
      Id, Status.ToString(), TotalCostUsd, ProjectId, OwnerUserId, Activity));
  }

  public void Fail(string reason)
  {
    Status = EExecutionStatus.Failed;
    FailureKind = EExecutionFailureKind.Execution;
    FailureReason = reason;
    CompletedAt = DateTime.UtcNow;
    CloseOpenStepRuns(CompletedAt.Value, markFailed: true);

    AddDomainEvent(new WorkflowCompletedEvent(
      Id, $"Failed: {reason}", TotalCostUsd, ProjectId, OwnerUserId, Activity));
  }

  /// <summary>
  /// Versao hook-driven: aceita endedAt explicito + verdict opcional.
  /// </summary>
  public void Fail(DateTime endedAt, string reason, string? finalVerdict = null)
  {
    Status = EExecutionStatus.Failed;
    FailureKind = EExecutionFailureKind.Execution;
    FailureReason = reason;
    FinalVerdict = finalVerdict;
    CompletedAt = endedAt.ToUniversalTime();
    CloseOpenStepRuns(CompletedAt.Value, markFailed: true);

    AddDomainEvent(new WorkflowCompletedEvent(
      Id, $"Failed: {reason}", TotalCostUsd, ProjectId, OwnerUserId, Activity));
  }

  public void Cancel()
  {
    Status = EExecutionStatus.Cancelled;
    CompletedAt = DateTime.UtcNow;
    CloseOpenStepRuns(CompletedAt.Value);
    ReleaseClaim();
  }

  /// <summary>
  /// Cancela a execucao POR DECISAO DE ALGUEM, guardando quem pediu e por que (RIC-227,
  /// Frente 6).
  ///
  /// <para>Ate aqui nao havia como parar uma execucao: o unico caminho era editar o banco na
  /// mao, e o worker sobrescrevia o status ao encerrar — gravar "Cancelada" enquanto ele
  /// segurava a execucao virava "Falhou" segundos depois. Sem cancelamento, uma execucao
  /// errada custava o tempo inteiro dela: em 03/08 foram tres tentativas de 60 minutos numa
  /// falha conhecida desde a primeira.</para>
  ///
  /// <para>Cancelamento e COOPERATIVO: isto marca a decisao, e quem esta executando percebe no
  /// proprio ciclo de posse e para. Matar o processo por fora deixaria CLI orfa gastando token
  /// e escrevendo em disco, invisivel para o Portal.</para>
  /// </summary>
  /// <param name="reason">Motivo legivel, que aparece na tela e no historico.</param>
  /// <param name="cancelledBy">Quem pediu. Null quando a origem e o proprio sistema.</param>
  public void CancelRequested(string reason, Guid? cancelledBy = null)
  {
    if (IsInTerminalState)
      return;

    Status = EExecutionStatus.Cancelled;
    CompletedAt = DateTime.UtcNow;
    FailureReason = string.IsNullOrWhiteSpace(reason)
      ? "Execucao cancelada."
      : reason.Trim();
    FailureKind = EExecutionFailureKind.None;
    CancelledBy = cancelledBy;
    CloseOpenStepRuns(CompletedAt.Value);
    ReleaseClaim();
  }
}
