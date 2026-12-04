using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Shared.Git;

namespace PeopleBudget.Orchestrator.Application.Mappings;

public static class ExecutionMappings
{
  public static ExecutionDto ToDto(this WorkflowExecution execution) => new(
    execution.Id.ToString(),
    execution.WorkflowId.Value.ToString(),
    execution.Sprint,
    execution.Activity,
    execution.Status.ToString(),
    execution.Context,
    execution.Projects.ToList(),
    execution.Workspace?.ToDto(),
    execution.Steps.Select(s => s.ToDto()).OrderBy(s => s.StepOrder).ToList(),
    execution.Actions.Select(a => a.ToDto()).OrderBy(a => a.StartedAt).ToList(),
    execution.Artifacts.Select(a => a.ToDto()).OrderBy(a => a.CreatedAt).ToList(),
    execution.TotalTokens,
    execution.TotalCostUsd,
    execution.StartedAt,
    execution.CompletedAt,
    execution.Duration.ToString(@"hh\:mm\:ss"),
    execution.ActivityId?.ToString(),
    execution.ActivityName,
    execution.WorkflowName,
    execution.FinalVerdict,
    execution.StepRuns
      .Select(r => new ExecutionStepRunDto(
        r.Id.ToString(),
        r.AgentId?.ToString(),
        r.AgentName,
        r.StepOrder,
        r.StartedAt,
        r.EndedAt,
        r.DurationSeconds,
        r.Retries,
        r.OutputSummary,
        r.LastRetryReason,
        r.TokensUsed,
        r.CostUsd,
        r.SubProjectId?.ToString(),
        r.SubProjectName,
        r.ExecutionMode,
        r.Failed,
        r.IsSkipped,
        r.TurnIndex,
        r.Turns,
        r.ApiDurationMs,
        r.CostReported,
        r.TokensEstimated,
        r.TokensNotMeasured,
        r.UsageSource,
        r.InputTokens,
        r.OutputTokens,
        r.CacheReadTokens,
        r.CacheWriteTokens))
      .OrderBy(r => r.StepOrder)
      .ThenBy(r => r.TurnIndex ?? 0)
      .ThenBy(r => r.StartedAt)
      .ToList(),
    execution.StatusId.ToString(),
    execution.StatusName,
    execution.ProjectId?.ToString(),
    execution.ProjectName,
    execution.PlannedSteps
      .Select(p => new ExecutionPlannedStepDto(
        p.Order,
        p.AgentName,
        p.RequiresApproval,
        p.StepType,
        p.StepId == Guid.Empty ? null : p.StepId.ToString(),
        p.ConditionalField,
        p.NextStepIdOnFailure?.ToString(),
        p.JoinPolicy,
        p.Routes.Select(r => new ExecutionPlannedRouteDto(
          r.Field,
          r.Operator,
          r.Value,
          r.TargetStepId.ToString(),
          r.IsDefault,
          r.Verdict,
          r.MaxIterations)).ToList()))
      .OrderBy(p => p.Order)
      .ToList(),
    execution.FailureReason,
    execution.ApprovalFeedback,
    execution.IsQueued,
    execution.LoopIterations
      .Select(l => new ExecutionLoopIterationDto(
        l.FromStepId?.ToString(),
        l.ToStepId.ToString(),
        l.Count))
      .ToList(),
    execution.Issue,
    execution.HealthWarnings
      .Select(w => new ExecutionHealthWarningDto(w.Code, w.Target, w.Message, w.DetectedAt))
      .OrderBy(w => w.DetectedAt)
      .ToList(),
    execution.HumanHandoffsRequired,
    execution.HumanFinalApproval,
    execution.PendingHumanHandoff?.StepOrder,
    execution.TechnicalAdvisories.Select(a => new ExecutionTechnicalAdvisoryDto(a.StepOrder, a.StepRunId, a.Message, a.CreatedAt, a.ItemId)).ToList());

  public static ExecutionSummaryDto ToSummaryDto(this WorkflowExecution execution)
  {
    var current = execution.StepRuns
      .OrderBy(r => r.StartedAt)
      .LastOrDefault(r => r.EndedAt == null)
      ?? execution.StepRuns.OrderBy(r => r.StartedAt).LastOrDefault();

    var done = execution.StepRuns.Count(r => r.EndedAt != null);
    var total = execution.StepRuns.Count;
    var (issueKey, issueTitle) = execution.SplitIssue();

    return new ExecutionSummaryDto(
      execution.Id.ToString(),
      execution.ActivityId?.ToString(),
      execution.ActivityName,
      execution.WorkflowName,
      execution.Status.ToString(),
      execution.StartedAt,
      execution.CompletedAt,
      execution.Duration.ToString(@"hh\:mm\:ss"),
      current?.AgentName,
      current?.StepOrder,
      done,
      total,
      execution.TotalTokens,
      execution.TotalCostUsd,
      execution.OwnerUserId,
      execution.StatusId.ToString(),
      execution.StatusName,
      execution.ProjectId?.ToString(),
      execution.ProjectName,
      execution.IsQueued,
      Issue: issueKey,
      IssueTitle: issueTitle);
  }

  /// <summary>
  /// Separa a denormalizacao <c>"CODIGO - Titulo"</c> (gravada no disparo em
  /// <c>ActivityName</c>) em chave e titulo da ISSUE. Sem o separador, o texto inteiro e a
  /// chave. Execucao legada sem <c>ActivityName</c> cai no campo <c>Activity</c>.
  /// </summary>
  public static (string? Key, string? Title) SplitIssue(this WorkflowExecution execution)
  {
    var raw = !string.IsNullOrWhiteSpace(execution.ActivityName) ? execution.ActivityName : execution.Activity;
    if (string.IsNullOrWhiteSpace(raw)) return (null, null);

    var key = WorkingBranchName.IssueKeyOf(raw);
    var title = WorkingBranchName.IssueTitleOf(raw);
    return (key.Length == 0 ? null : key, title.Length == 0 ? null : title);
  }

  /// <summary>Rotulo da ISSUE para o painel: <c>"CHAVE · Titulo"</c>; sem titulo, so a chave;
  /// sem nada cadastrado, o inicio do id da execucao (ultimo recurso).</summary>
  public static string IssueLabel(this WorkflowExecution execution)
  {
    var (key, title) = execution.SplitIssue();
    if (key is not null && title is not null) return $"{key} · {title}";
    return key ?? title ?? execution.Id.ToString()[..8];
  }

  public static ExecutionStepDto ToDto(this ExecutionStepResult step) => new(
    step.StepId.ToString(),
    step.AgentId.Value.ToString(),
    step.AgentName,
    step.StepOrder,
    step.TokensUsed,
    step.CostUsd,
    step.Output,
    step.CompletedAt,
    step.Verdict == EStepVerdict.None ? null : step.Verdict.ToString(),
    step.Fields?.ToDictionary(pair => pair.Key, pair => pair.Value.ToList()),
    step.Feedback,
    step.Kind.ToString(),
    step.RanAgent);

  public static ExecutionWorkspaceDto ToDto(this ExecutionWorkspaceInfo workspace) => new(
    workspace.RootPath,
    workspace.SourceRepositoryPath,
    workspace.RepositoryPath,
    workspace.WorkingBranch,
    workspace.ArtifactsPath,
    workspace.LogsPath,
    workspace.SubProjectId,
    workspace.SubProjectName);

  public static ExecutionActionDto ToDto(this ExecutionActionResult action) => new(
    action.ActionId.ToString(),
    action.ActionType,
    action.Target,
    action.Status,
    action.Output,
    action.Error,
    action.StartedAt,
    action.CompletedAt);

  public static ExecutionArtifactDto ToDto(this ExecutionArtifact artifact) => new(
    artifact.ArtifactId.ToString(),
    artifact.Name,
    artifact.Path,
    artifact.ArtifactType,
    artifact.CreatedAt);
}
