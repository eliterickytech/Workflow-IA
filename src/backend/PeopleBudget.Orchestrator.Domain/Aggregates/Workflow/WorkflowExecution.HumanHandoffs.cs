using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

public sealed record HumanHandoffCheckpoint(int StepOrder, Guid StepRunId, string AgentName,
  List<int> NextStepOrders, int AdjustmentStepOrder, string Output,
  EStepVerdict TechnicalVerdict, string? Findings,
  IReadOnlyDictionary<string, IReadOnlyList<string>>? Fields = null, string? CheckpointKind = null);

public sealed record HumanHandoffApproval(HumanHandoffCheckpoint Handoff, Guid DecidedBy, DateTime DecidedAt, string? Comment);
public sealed record ExecutionTechnicalAdvisory(int StepOrder, Guid StepRunId, string Message, DateTime CreatedAt, string? ItemId = null);

public partial class WorkflowExecution
{
  private List<HumanHandoffApproval> _humanHandoffApprovals = new();
  private List<ExecutionTechnicalAdvisory> _technicalAdvisories = new();
  private List<HumanHandoffCheckpoint> _additionalHumanHandoffs = new();
  public bool HumanHandoffsRequired { get; private set; }
  public DateTime? HumanHandoffPolicyStartedAt { get; private set; }
  public bool HumanFinalApproval { get; private set; }
  public HumanHandoffCheckpoint? PendingHumanHandoff { get; private set; }

  /// <summary>Seleciona apenas o gate indicado, preservando os demais ramos em espera.</summary>
  public bool SelectHumanHandoff(int stepOrder)
  {
    if (PendingHumanHandoff?.StepOrder == stepOrder) return true;
    var other = _additionalHumanHandoffs.FirstOrDefault(h => h.StepOrder == stepOrder);
    if (other is null) return false;
    _additionalHumanHandoffs.Remove(other);
    if (PendingHumanHandoff is { } current) _additionalHumanHandoffs.Add(current);
    PendingHumanHandoff = other;
    return true;
  }

  private void RemoveSelectedHandoff()
  {
    PendingHumanHandoff = _additionalHumanHandoffs.OrderBy(h => h.StepOrder).FirstOrDefault();
    if (PendingHumanHandoff is not null) _additionalHumanHandoffs.Remove(PendingHumanHandoff);
  }
  public IReadOnlyList<HumanHandoffApproval> HumanHandoffApprovals => _humanHandoffApprovals.AsReadOnly();
  public IReadOnlyList<ExecutionTechnicalAdvisory> TechnicalAdvisories => _technicalAdvisories.AsReadOnly();

  public void RequireHumanHandoffs()
  {
    if (HumanHandoffsRequired) return;
    HumanHandoffsRequired = true;
    if (StepRuns.Count > 0) HumanHandoffPolicyStartedAt = DateTime.UtcNow;
  }

  /// <summary>Adapta a pausa legada de uma etapa encerrada sem repetir o agente ou fabricar aprovacao.</summary>
  public bool RestoreLegacyHumanHandoff(Workflow workflow, int stepOrder)
  {
    if (!workflow.HumanHandoffsRequired || workflow.IsHarness || Status != EExecutionStatus.AwaitingApproval
      || Driver == EExecutionDriver.ExternalCli || PendingHumanHandoff is not null) return false;
    if (workflow.Id != WorkflowId) throw new DomainException("Workflow da aprovacao nao corresponde a execucao.");
    if (!AwaitingStepOrders.Contains(stepOrder)) throw new DomainException("A etapa desta aprovacao nao esta mais pendente.");
    var run = StepRuns.LastOrDefault(r => r.StepOrder == stepOrder && r.TurnIndex is null);
    if (run is null) return false;
    if (run.EndedAt is null) throw new DomainException("A etapa ainda esta em andamento; aguarde seu encerramento.");
    var step = workflow.Steps.SingleOrDefault(s => s.Order == stepOrder)
      ?? throw new DomainException("Etapa ausente no workflow atual.");
    var result = Steps.LastOrDefault(s => s.StepOrder == stepOrder && s.CompletedAt >= run.StartedAt);
    var verdict = run.Failed ? EStepVerdict.Blocked : result?.Verdict ?? EStepVerdict.None;
    var output = result?.Output ?? run.OutputSummary ?? ApprovalFeedback ?? "Etapa encerrada sem resumo.";
    var implementer = workflow.Steps.OrderBy(s => s.Order)
      .FirstOrDefault(s => s.Order <= stepOrder && s.AgentName is "ExpertDeveloper" or "FrontendSpecialist");
    RequireHumanHandoffs();
    if (HumanHandoffApprovals.Count == 0) HumanHandoffPolicyStartedAt = run.StartedAt;
    AwaitHumanHandoff(new(stepOrder, run.Id, run.AgentName, WorkflowHandoffPolicy.Targets(workflow, step, result?.Fields),
      StageChecklistPolicy.IsImplementer(run.AgentName) ? stepOrder : implementer?.Order ?? stepOrder,
      output, verdict, ApprovalFeedback, result?.Fields));
    return true;
  }

  public void RecordTechnicalAdvisory(int order, string message, string? itemId = null)
  {
    var run = StepRuns.LastOrDefault(r => r.StepOrder == order && r.TurnIndex is null);
    if (run is null || string.IsNullOrWhiteSpace(message)) return;
    if (_technicalAdvisories.Any(a => a.StepRunId == run.Id && a.Message == message && a.ItemId == itemId)) return;
    _technicalAdvisories.Add(new(order, run.Id, message, DateTime.UtcNow, itemId));
  }

  public void AwaitHumanHandoff(HumanHandoffCheckpoint handoff)
  {
    if (!HumanHandoffsRequired) throw new DomainException("Workflow sem politica de handoff humano.");
    var run = StepRuns.LastOrDefault(r => r.StepOrder == handoff.StepOrder && r.TurnIndex is null);
    if (run is null || run.Id != handoff.StepRunId) throw new DomainException("Tentativa de handoff desatualizada.");
    if (PendingHumanHandoff is { } pending && pending.StepOrder != handoff.StepOrder)
    {
      _additionalHumanHandoffs.RemoveAll(h => h.StepOrder == handoff.StepOrder);
      _additionalHumanHandoffs.Add(handoff);
    }
    else PendingHumanHandoff = handoff;
    HumanFinalApproval = false;
    AwaitApproval(handoff.Findings, handoff.StepOrder);
  }

  private void ApproveHumanHandoff(Guid? decidedBy, string? feedback)
  {
    var handoff = PendingHumanHandoff!;
    if (decidedBy is not { } actor || actor == Guid.Empty)
      throw new DomainException("O handoff exige a identidade do usuario humano autenticado.");
    var current = StepRuns.LastOrDefault(r => r.StepOrder == handoff.StepOrder && r.TurnIndex is null);
    if (current?.Id != handoff.StepRunId) throw new DomainException("A tentativa mudou; atualize a aprovacao humana.");
    _humanHandoffApprovals.Add(new(handoff, actor, DateTime.UtcNow, feedback));
    AwaitingStepOrders.Remove(handoff.StepOrder);
    foreach (var next in handoff.NextStepOrders)
      if (!AwaitingStepOrders.Contains(next)) AwaitingStepOrders.Add(next);
    HumanFinalApproval = handoff.NextStepOrders.Count == 0 && AwaitingStepOrders.Count == 0;
    RemoveSelectedHandoff();
    HumanFinalApproval = HumanFinalApproval && PendingHumanHandoff is null;
    ApprovalBypassed = false;
  }

  public bool HasHumanApprovalForLatestRun(int order)
  {
    var run = StepRuns.LastOrDefault(r => r.StepOrder == order && r.TurnIndex is null);
    return run is not null && _humanHandoffApprovals.Any(a => a.Handoff.StepRunId == run.Id);
  }

  public void ContinueDeveloperAfterPlanApproval()
  {
    if (Status != EExecutionStatus.AwaitingApproval || PendingHumanHandoff is not { } handoff || !StageChecklistPolicy.IsImplementer(handoff.AgentName))
      throw new DomainException("Nao ha aprovacao do plano do desenvolvedor aguardando decisao.");
    RemoveQueuedConvergences();
    PendingHumanHandoff = handoff with { NextStepOrders = [handoff.StepOrder], CheckpointKind = "acceptance-plan" };
  }

  private void RemoveQueuedConvergences()
    => AwaitingStepOrders.RemoveAll(order => _plannedSteps.Any(s => s.Order == order && s.StepType == nameof(EStepType.Join)));

  private void ValidateHumanCompletion()
  {
    if (!HumanFinalApproval || PendingHumanHandoff is not null || AwaitingStepOrders.Count > 0)
      throw new DomainException("O encerramento exige aprovacao humana do ultimo handoff.");
    var runs = StepRuns.Where(r => r.TurnIndex is null && !r.IsSkipped).GroupBy(r => r.StepOrder).Select(g => g.Last()).ToList();
    var governed = runs.Where(r => HumanHandoffPolicyStartedAt is null || r.StartedAt >= HumanHandoffPolicyStartedAt).ToList();
    if (governed.Count == 0 || governed.Any(r => !_humanHandoffApprovals.Any(a => a.Handoff.StepRunId == r.Id)))
      throw new DomainException("Ha etapa sem aprovacao humana da tentativa atual.");
    var verdicts = governed.Select(r => _humanHandoffApprovals.Last(a => a.Handoff.StepRunId == r.Id).Handoff.TechnicalVerdict)
      .Concat(runs.Except(governed).Select(r => Steps.LastOrDefault(s => s.StepOrder == r.StepOrder)?.Verdict ?? EStepVerdict.None)).ToList();
    FinalVerdict = StepVerdictReader.ExternalName(verdicts.Contains(EStepVerdict.Blocked) ? EStepVerdict.Blocked
      : verdicts.Contains(EStepVerdict.Adjust) ? EStepVerdict.Adjust : EStepVerdict.Delivered);
  }
}
