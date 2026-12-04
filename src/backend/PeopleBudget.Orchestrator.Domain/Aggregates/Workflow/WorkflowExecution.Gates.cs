using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Events;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

/// <summary>
/// aprovacao humana entre etapas — uma face do <see cref="WorkflowExecution"/>.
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
  public void AwaitApproval(string? feedback = null, int? stepOrder = null)
  {
    Status = EExecutionStatus.AwaitingApproval;
    ApprovalFeedback = feedback;

    if (stepOrder is int order && !AwaitingStepOrders.Contains(order))
      AwaitingStepOrders.Add(order);
  }

  /// <summary>
  /// Consome UM passo pendente, o de menor ordem — a retomada entra num ramo por vez, e os
  /// demais continuam registrados para as proximas.
  ///
  /// <para>Menor ordem primeiro para o avanco ser estavel: os nos param em ordem
  /// indeterminada, e sem criterio a retomada escolheria um ramo diferente a cada rodada.</para>
  /// </summary>
  public int? ConsumeAwaitingStepOrder()
  {
    if (AwaitingStepOrders.Count == 0)
      return null;

    var next = AwaitingStepOrders.Min();
    AwaitingStepOrders.Remove(next);
    return next;
  }

  /// <summary>Retoma juntos os ramos liberados; handoffs pendentes ainda exigem decisao.</summary>
  public List<int> ConsumeReadyStepOrders()
  {
    if (PendingHumanHandoff is not null) throw new DomainException("Ha handoff humano aguardando decisao.");
    var ready = AwaitingStepOrders.Distinct().OrderBy(o => o).ToList();
    AwaitingStepOrders.Clear();
    return ready;
  }

  public void Approve(string? feedback = null, Guid? decidedBy = null)
  {
    if (Status != EExecutionStatus.AwaitingApproval)
      throw new DomainException("Cannot approve an execution that is not awaiting approval.");

    ApprovalFeedback = feedback;
    if (HumanHandoffsRequired && PendingHumanHandoff is not null)
    {
      ApproveHumanHandoff(decidedBy, feedback);
      return;
    }
    ApprovalBypassed = true;
  }

  /// <summary>Consome o bypass (zera). Chamado pelo executor logo apos pular
  /// o gate de AwaitApproval do step recem-aprovado.</summary>
  public void ConsumeApprovalBypass() => ApprovalBypassed = false;

  /// <summary>
  /// Marca a execucao para REEXECUTAR o step pausado com o comentario do usuario
  /// (verdito "ajustar", RIC-209). Diferente de <see cref="Approve"/>: nao concede
  /// bypass, porque o objetivo e refazer o step com a orientacao — nao pula-lo.
  /// </summary>
  public void RequestAdjustment(string feedback)
  {
    if (Status != EExecutionStatus.AwaitingApproval)
      throw new DomainException("Cannot adjust an execution that is not awaiting approval.");
    if (string.IsNullOrWhiteSpace(feedback))
      throw new DomainException("Adjustment requires feedback.");

    ApprovalFeedback = feedback.Trim();
    ApprovalBypassed = false;
    if (HumanHandoffsRequired && PendingHumanHandoff is { } handoff)
    {
      RemoveQueuedConvergences();
      foreach (var next in handoff.NextStepOrders.Where(n => n != handoff.StepOrder)) AwaitingStepOrders.Remove(next);
      AwaitingStepOrders.Remove(handoff.StepOrder);
      if (!AwaitingStepOrders.Contains(handoff.AdjustmentStepOrder)) AwaitingStepOrders.Add(handoff.AdjustmentStepOrder);
      RemoveSelectedHandoff();
      HumanFinalApproval = false;
    }
  }

  /// <summary>Le e ZERA o feedback de aprovacao. O executor injeta o valor na
  /// entrada do grafo; manter o texto depois disso faria a orientacao do usuario
  /// reaparecer em toda retomada seguinte.</summary>
  public string? ConsumeApprovalFeedback()
  {
    var feedback = ApprovalFeedback;
    ApprovalFeedback = null;
    return feedback;
  }

  public void Reject(string feedback)
  {
    Status = EExecutionStatus.Rejected;
    ApprovalFeedback = feedback;
    CompletedAt = DateTime.UtcNow;
    CloseOpenStepRuns(CompletedAt.Value);
  }
}
