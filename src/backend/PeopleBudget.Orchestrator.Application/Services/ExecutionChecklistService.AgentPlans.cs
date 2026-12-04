using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Application.Services;

public sealed partial class ExecutionChecklistService
{
  private static IReadOnlyList<(int Order, string AgentName)> PlannedStages(WorkflowExecution execution)
  {
    var all = execution.PlannedSteps.Select(s => (s.Order, s.AgentName))
      .Concat(execution.StepRuns.Where(r => !r.IsSkipped).Select(r => (r.StepOrder, r.AgentName))).Distinct().OrderBy(s => s.Item1).ToList();
    if (execution.PlannedSteps.OrderBy(s => s.Order).FirstOrDefault()?.AgentName != "RequirementsAnalyst") return all;
    var routing = execution.HumanHandoffApprovals.LastOrDefault(a => a.Handoff.AgentName == "RequirementsAnalyst");
    if (routing is null) return all;
    var active = routing.Handoff.NextStepOrders.Concat(execution.StepRuns.Where(r => !r.IsSkipped).Select(r => r.StepOrder)).ToHashSet();
    return all.Where(s => !StageChecklistPolicy.IsImplementer(s.AgentName) || active.Contains(s.Item1)).ToList();
  }

  private async Task<(WorkflowExecution Execution, ExecutionStepRun Run)> AgentRunAsync(Guid executionId, int order, Guid runId, CancellationToken ct)
  {
    var execution = await _executions.GetByIdAsync(executionId, ct) ?? throw new DomainException("Execucao nao encontrada.");
    var run = execution.StepRuns.LastOrDefault(r => r.StepOrder == order);
    if (execution.IsInTerminalState || run is null || run.Id != runId || run.EndedAt is not null || !StageChecklistPolicy.IsImplementer(run.AgentName))
      throw new DomainException("O planejamento exige a tentativa atual de um implementador em andamento.");
    var actor = Models.MongoReview.MongoReviewActorContext.Current;
    if (actor is not null && (actor.ExecutionId != executionId || actor.AgentName != run.AgentName))
      throw new DomainException("O agente so pode alterar seu proprio plano.");
    return (execution, run);
  }

  public async Task RegisterAgentWorkspaceAsync(Guid executionId, int stepOrder, Guid stepRunId, ExecutionWorkspaceInfo workspace, CancellationToken ct = default)
  {
    var (execution, _) = await AgentRunAsync(executionId, stepOrder, stepRunId, ct);
    await WithStagesAsync(await MutateAsync(executionId, checklist =>
    {
      var before = checklist.Version;
      if (execution.HumanHandoffsRequired) checklist.RequireAcceptanceApproval(DateTime.UtcNow);
      checklist.InitializeAgentPlans(PlannedStages(execution), DateTime.UtcNow, removeUnstartedOutsideScope: true);
      checklist.BindAgentPlan(stepOrder, stepRunId, workspace.RepositoryPath, workspace.SubProjectId, workspace.SubProjectName, DateTime.UtcNow);
      return checklist.Version != before;
    }, ct), ct, synchronize: true);
  }

  public async Task<ExecutionChecklistDto> SetAgentPlanAsync(Guid executionId, int stepOrder, Guid stepRunId,
    IReadOnlyList<AgentPlanCriterionInput> criteria, string? noImpactReason, CancellationToken ct = default)
  {
    await AgentRunAsync(executionId, stepOrder, stepRunId, ct);
    return await WithStagesAsync(await MutateAsync(executionId, checklist =>
    {
      var before = checklist.Version;
      checklist.SetAgentPlan(stepOrder, stepRunId, criteria, noImpactReason, DateTime.UtcNow);
      return checklist.Version != before;
    }, ct), ct, synchronize: true);
  }

  private static AcceptanceScopeDto? ScopeDto(AcceptanceScopeCheckpoint? scope)
    => scope is null ? null : new(scope.Id, scope.StepOrder, scope.StepRunId, scope.RequestedAt,
      scope.Criteria, scope.ApprovedCriterionIds, scope.ApprovedBy, scope.ApprovedAt, scope.GateId, scope.NoImpactReason);

  private static IReadOnlyList<ExecutionChecklistItemDto> AgentItems(ExecutionChecklist checklist, AgentDevelopmentPlan plan)
  {
    var result = new List<ExecutionChecklistItemDto>();
    foreach (var item in checklist.Items.Where(i => i.Kind == EChecklistItemKind.Criterion && plan.CriterionIds.Contains(i.Id)))
    {
      var proof = checklist.StageEvidence.LastOrDefault(e => e.StepOrder == plan.StepOrder && e.StepRunId == plan.StepRunId && e.ItemId == item.Id && e.PlanRevision == plan.Revision);
      result.Add(new(item.Id, "Criterion", false, item.Title, item.Order, checklist.IsAgentItemChecked(plan, item.Id),
        proof?.CheckedAt, plan.AgentName, proof?.Evidence, checklist.IsInStageScope(plan.StepOrder, item.Id), Status: proof is null ? "Pending" : proof.Succeeded ? "Succeeded" : "Failed"));
    }
    foreach (var task in plan.Tasks)
    {
      var proof = checklist.StageEvidence.LastOrDefault(e => e.StepOrder == plan.StepOrder && e.StepRunId == plan.StepRunId && e.ItemId == task.Id && e.PlanRevision == plan.Revision);
      result.Add(new(task.Id, "Task", false, task.Title, result.Count, proof?.Succeeded == true,
        proof?.CheckedAt, plan.AgentName, proof?.Evidence, checklist.IsInStageScope(plan.StepOrder, task.CriterionId), task.CriterionId, proof is null ? "Pending" : proof.Succeeded ? "Succeeded" : "Failed"));
    }
    return result;
  }
}
