using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Models;
using PeopleBudget.Orchestrator.Domain.Catalogs;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Services;

public partial class WorkflowStepRuntimeService
{
  private const int MaxAcceptanceReworks = 2;
  private readonly IExecutionChecklistService? _checklist;

  /// <summary>Retoma CAs incompletos na mesma tentativa, antes de entregar ao gate humano.</summary>
  private async Task<string?> AcceptanceReworkPromptAsync(WorkflowStepExecutionContext context,
    int reworks, CliUsage? measured, CancellationToken ct)
  {
    if (_checklist is null || !Domain.Aggregates.Workflow.StageChecklistPolicy.IsImplementer(context.Agent.Name)) return null;
    var checklist = await _checklist.EnsureAsync(context.Execution.Id, ct);
    var stage = checklist?.Stages?.SingleOrDefault(s => s.StepOrder == context.Step.Order);
    var ownItems = stage?.DevelopmentItems ?? checklist?.Items;
    var pending = ownItems?.Where(i => i.Kind == "Criterion" && !i.Checked && i.InApprovedScope).OrderBy(i => i.Order).ToList();
    if (checklist?.StagePolicyVersion >= 2 && stage?.PlanRegistered != true)
      pending = [new Application.DTOs.ExecutionChecklistItemDto("plan", "Criterion", false,
        "Registre somente os CAs e tarefas do seu repositorio com checklist_set_steps (stepOrder, stepRunId, criteria) e solicite acceptance-plan. Nao desenvolva antes do gate humano.", 0, false, null, null, null)];
    if (pending is not { Count: > 0 }) return null;
    var criteria = string.Join("\n", pending.Select(i => $"- [{i.Id}] {i.Title}"));
    var spent = context.Execution.TotalCostUsd + LlmUsageEstimator.CostOf(measured);
    var tokens = context.Execution.TotalTokens + (measured?.TotalTokens ?? 0);
    var reason = reworks >= MaxAcceptanceReworks ? "Limite de retomadas automaticas atingido."
      : _budget?.MaxExecutionCostUsd > 0 && spent >= _budget.MaxExecutionCostUsd ? "Orcamento de custo atingido."
      : _budget?.MaxExecutionTokens > 0 && tokens >= _budget.MaxExecutionTokens ? "Orcamento de tokens atingido." : null;
    var template = reason is null && _promptTemplates is not null
      ? await _promptTemplates.GetByNameAsync(AgentPromptTemplateNames.AcceptanceCriteriaRework, ct) : null;
    if (reason is null && (template is not { IsActive: true } || string.IsNullOrWhiteSpace(template.Content)))
      reason = "Template de retomada de criterios ausente ou inativo no Portal.";
    var now = DateTime.UtcNow;
    context.Execution.AddActionResult("checklist.acceptance-rework", context.Agent.Name,
      reason is null ? "Running" : "Pending", criteria, reason, now, now);
    if (reason is not null) return null;
    return template!.Content.Replace("{{PendingCriteria}}", criteria, StringComparison.Ordinal)
      .Replace("{{ExecutionId}}", context.Execution.Id.ToString(), StringComparison.Ordinal);
  }
}
