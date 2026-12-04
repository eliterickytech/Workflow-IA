using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>Os dois endpoints humanos aplicam a mesma decisao de escopo do plano.</summary>
public static class AcceptanceScopeDecision
{
  public static async Task ApplyAsync(WorkflowExecution execution, ExecutionGate gate, IExecutionChecklistService? service,
    Guid actor, IReadOnlyList<string>? selected, CancellationToken ct)
  {
    if (execution.PendingHumanHandoff is not { } handoff || !StageChecklistPolicy.IsImplementer(handoff.AgentName)) return;
    if (service is null)
    {
      if (handoff.CheckpointKind == "acceptance-plan") throw new DomainException("Servico de aprovacao do plano indisponivel.");
      return;
    }
    var checklist = await service.EnsureAsync(execution.Id, ct);
    var stage = checklist?.Stages?.SingleOrDefault(s => s.StepOrder == handoff.StepOrder);
    var scope = stage?.AcceptanceScope ?? (checklist is { StagePolicyVersion: < 2 } ? checklist.AcceptanceScope : null);
    var criteria = stage?.DevelopmentItems ?? checklist?.Items;
    if (handoff.CheckpointKind == "acceptance-plan" && scope is null)
      throw new DomainException("Plano indisponivel para aprovacao. Atualize a tela.");
    if (checklist is null || criteria is null) return;
    if (handoff.CheckpointKind != "acceptance-plan" && scope?.ApprovedAt is not null
      && !criteria.Any(i => i.Kind == "Criterion" && !i.Checked && i.InApprovedScope)) return;
    if (actor == Guid.Empty) throw new DomainException("A aprovacao do escopo exige usuario humano autenticado.");
    Guid? expectedScopeId = null;
    if (handoff.CheckpointKind == "acceptance-plan")
    {
      try
      {
        using var details = System.Text.Json.JsonDocument.Parse(gate.Details ?? "{}");
        expectedScopeId = details.RootElement.GetProperty("scopeId").GetGuid();
      }
      catch (Exception error) when (error is System.Text.Json.JsonException or KeyNotFoundException or FormatException or InvalidOperationException)
      { throw new DomainException("Gate do plano sem identificador de escopo valido. Atualize a aprovacao."); }
    }
    var approved = await service.ApproveAcceptanceScopeAsync(execution.Id, handoff.StepOrder, gate.Id, actor, selected, ct, expectedScopeId);
    var approvedScope = approved.Stages?.SingleOrDefault(s => s.StepOrder == handoff.StepOrder)?.AcceptanceScope ?? approved.AcceptanceScope!;
    gate.RecordApprovedCriteria(approvedScope.ApprovedCriterionIds!,
      allowEmpty: approvedScope.Criteria.Count == 0 && !string.IsNullOrWhiteSpace(approvedScope.NoImpactReason));
    if (handoff.CheckpointKind == "acceptance-plan" || checklist.Stages?.SingleOrDefault(s => s.StepOrder == handoff.StepOrder)?.Items.SingleOrDefault(i => i.Id == "diff-check")?.Checked != true)
      execution.ContinueDeveloperAfterPlanApproval();
  }
}
