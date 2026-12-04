using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

namespace PeopleBudget.Orchestrator.Application.Queries.Executions;

/// <summary>
/// Tela "Handoff e Tokens": as passagens de bastao entre etapas das execucoes iniciadas nos
/// ultimos <paramref name="Days"/> dias, com tokens e custo de cada entrega.
///
/// <para>Escopo identico ao dos paineis: projeto ativo da sessao (nunca alem do acessivel),
/// recorte de equipe via <see cref="TeamActivityScope"/> e, para quem nao e admin, so as
/// execucoes do proprio usuario.</para>
/// </summary>
public record ListHandoffsQuery(
  Guid? ProjectId,
  string? OwnerUserId = null,
  int Days = ListHandoffsQueryHandler.DefaultDays,
  int Limit = ListHandoffsQueryHandler.DefaultLimit) : IRequest<HandoffsDto>;

public class ListHandoffsQueryHandler : IRequestHandler<ListHandoffsQuery, HandoffsDto>
{
  public const int DefaultDays = 30;
  public const int DefaultLimit = 50;
  private const int MaxDays = 365;
  private const int MaxLimit = 200;

  /// <summary>Folga da busca quando o corte de equipe roda em memoria.</summary>
  private const int TeamFetchFactor = 4;

  private readonly IWorkflowExecutionRepository _executions;
  private readonly IWorkflowRepository _workflows;
  private readonly IActivityRepository _activities;
  private readonly ICurrentUserService _currentUser;

  public ListHandoffsQueryHandler(
    IWorkflowExecutionRepository executions,
    IWorkflowRepository workflows,
    IActivityRepository activities,
    ICurrentUserService currentUser)
  {
    _executions = executions;
    _workflows = workflows;
    _activities = activities;
    _currentUser = currentUser;
  }

  public async Task<HandoffsDto> Handle(ListHandoffsQuery query, CancellationToken ct)
  {
    var days = query.Days <= 0 ? DefaultDays : Math.Min(query.Days, MaxDays);
    var limit = Math.Clamp(query.Limit, 1, MaxLimit);

    var scope = await _currentUser.GetProjectScopeAsync(query.ProjectId, ct);
    if (scope.IsEmpty) return Empty(days);
    var allowedProjects = scope.AllProjects ? null : (IReadOnlyCollection<Guid>)scope.ProjectIds;

    var teamActivityIds = await TeamActivityScope.ResolveActivityIdsAsync(_currentUser, _activities, ct);
    if (teamActivityIds is { Count: 0 }) return Empty(days);
    var teamSet = teamActivityIds?.ToHashSet();

    var fetch = teamSet is null ? limit : Math.Min(limit * TeamFetchFactor, MaxLimit * TeamFetchFactor);
    var (items, _) = await _executions.ListAsync(
      status: null,
      workflow: null,
      issue: null,
      from: DateTime.UtcNow.AddDays(-days),
      to: null,
      page: 1,
      pageSize: fetch,
      ownerUserId: query.OwnerUserId,
      activityId: null,
      allowedProjectIds: allowedProjects,
      ct: ct);

    var executions = items
      .Where(e => teamSet is null || (e.ActivityId is Guid activityId && teamSet.Contains(activityId)))
      .OrderByDescending(e => e.StartedAt)
      .Take(limit)
      .ToList();
    if (executions.Count == 0) return Empty(days);

    var workflows = await LoadWorkflowsAsync(executions, ct);

    var handoffs = executions
      .SelectMany(e => Build(e, workflows.TryGetValue(e.WorkflowId.Value, out var wf) ? wf : null))
      .OrderByDescending(h => h.HandedOffAt)
      .ToList();

    return new HandoffsDto(days, executions.Count, handoffs);
  }

  private async Task<Dictionary<Guid, WorkflowAggregate>> LoadWorkflowsAsync(
    IEnumerable<WorkflowExecution> executions, CancellationToken ct)
  {
    var result = new Dictionary<Guid, WorkflowAggregate>();
    foreach (var id in executions.Select(e => e.WorkflowId.Value).Distinct())
    {
      var workflow = await _workflows.GetByIdAsync(new WorkflowId(id), ct);
      if (workflow is not null) result[id] = workflow;
    }
    return result;
  }

  private static HandoffsDto Empty(int days) => new(days, 0, Array.Empty<HandoffDto>());

  /// <summary>Etapa do plano: agente esperado, gate e artefato declarado.</summary>
  private sealed record PlanStep(int Order, string AgentName, bool RequiresApproval, string? OutputArtifactPath);

  /// <summary>Turnos consecutivos da mesma etapa, tratados como uma entrega so.</summary>
  private sealed class StepBlock
  {
    public int Order { get; init; }
    public List<ExecutionStepRun> Runs { get; } = new();
    public DateTime Start => Runs.Min(r => r.StartedAt);
    public DateTime? End => Runs.All(r => r.EndedAt is not null) ? Runs.Max(r => r.EndedAt) : null;
  }

  /// <summary>
  /// Monta os handoffs de UMA execucao. Publico para teste: e a regra inteira da tela.
  /// O plano vem do snapshot da execucao (o que valia quando ela rodou); o cadastro do
  /// workflow entra para o artefato declarado e como plano quando nao ha snapshot.
  /// </summary>
  public static IReadOnlyList<HandoffDto> Build(WorkflowExecution execution, WorkflowAggregate? workflow)
  {
    var plan = BuildPlan(execution, workflow);
    var blocks = BuildBlocks(execution);
    if (blocks.Count == 0) return Array.Empty<HandoffDto>();

    var (issueKey, issueTitle) = execution.SplitIssue();
    var activity = execution.Activity ?? issueKey ?? string.Empty;
    var result = new List<HandoffDto>();

    for (var i = 0; i < blocks.Count; i++)
    {
      var block = blocks[i];
      if (block.End is not DateTime handedOffAt) continue;

      var next = i + 1 < blocks.Count ? blocks[i + 1] : null;
      plan.TryGetValue(block.Order, out var planStep);
      var failed = block.Runs.Any(r => r.Failed);

      string kind;
      string status;
      string? toAgent;
      int? toOrder;
      DateTime? receivedAt = null;
      long? waitSeconds = null;

      if (next is not null)
      {
        kind = next.Order < block.Order ? "return" : "forward";
        status = failed ? "failed" : "delivered";
        toAgent = AgentOf(next, plan);
        toOrder = next.Order;
        receivedAt = next.Start;
        waitSeconds = Math.Max(0L, (long)(next.Start - handedOffAt).TotalSeconds);
      }
      else
      {
        var expected = plan.Values.Where(p => p.Order > block.Order).OrderBy(p => p.Order).FirstOrDefault();
        status = failed ? "failed" : StatusWithoutSuccessor(execution.Status);
        kind = status == "waiting" ? "forward" : "final";
        toAgent = status == "waiting" ? expected?.AgentName : null;
        toOrder = status == "waiting" ? expected?.Order : null;
      }

      var agents = block.Runs.Select(r => r.AgentName).Where(a => !string.IsNullOrWhiteSpace(a))
        .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
      var turns = block.Runs.Where(r => r.Turns is not null).Select(r => r.Turns!.Value).ToList();
      var durations = block.Runs.Where(r => r.DurationSeconds is not null).Select(r => r.DurationSeconds!.Value).ToList();

      result.Add(new HandoffDto(
        Id: $"{execution.Id}:{i}",
        ExecutionId: execution.Id.ToString(),
        IssueKey: issueKey,
        IssueTitle: issueTitle,
        WorkflowName: execution.WorkflowName,
        ExecutionStatus: execution.Status.ToString(),
        FromAgent: AgentOf(block, plan),
        FromStepOrder: block.Order,
        Agents: agents,
        ToAgent: toAgent,
        ToStepOrder: toOrder,
        Kind: kind,
        Status: status,
        RequiresApproval: planStep?.RequiresApproval ?? false,
        StartedAt: block.Start,
        HandedOffAt: handedOffAt,
        ReceivedAt: receivedAt,
        WaitSeconds: waitSeconds,
        DurationSeconds: durations.Count == 0 ? null : durations.Sum(),
        Tokens: block.Runs.Sum(r => r.TokensUsed),
        CostUsd: block.Runs.Sum(r => r.CostUsd),
        CostReported: CostReportedOf(block),
        Turns: turns.Count == 0 ? null : turns.Sum(),
        Runs: block.Runs.Count,
        Retries: block.Runs.Sum(r => r.Retries),
        OutputSummary: block.Runs.Select(r => r.OutputSummary).LastOrDefault(s => !string.IsNullOrWhiteSpace(s)),
        ArtifactPath: ArtifactOf(execution, planStep, activity),
        ExecutionMode: block.Runs.Select(r => r.ExecutionMode).FirstOrDefault(m => m is not null)));
    }

    return result;
  }

  private static Dictionary<int, PlanStep> BuildPlan(WorkflowExecution execution, WorkflowAggregate? workflow)
  {
    var artifacts = workflow?.Steps
      .GroupBy(s => s.Order)
      .ToDictionary(g => g.Key, g => g.First().OutputArtifactPath)
      ?? new Dictionary<int, string?>();

    var plan = new Dictionary<int, PlanStep>();
    if (execution.PlannedSteps.Count > 0)
    {
      foreach (var p in execution.PlannedSteps)
        plan.TryAdd(p.Order, new PlanStep(p.Order, p.AgentName, p.RequiresApproval, artifacts.GetValueOrDefault(p.Order)));
    }
    else if (workflow is not null)
    {
      foreach (var s in workflow.Steps)
        plan.TryAdd(s.Order, new PlanStep(s.Order, s.AgentName, s.RequiresApproval, s.OutputArtifactPath));
    }
    return plan;
  }

  /// <summary>Etapas que rodaram, na ordem em que rodaram; etapa pulada por rota nao entrega nada.</summary>
  private static List<StepBlock> BuildBlocks(WorkflowExecution execution)
  {
    var blocks = new List<StepBlock>();
    foreach (var run in execution.StepRuns
      .Where(r => !r.IsSkipped)
      .OrderBy(r => r.StartedAt)
      .ThenBy(r => r.TurnIndex ?? 0))
    {
      var last = blocks.Count > 0 ? blocks[^1] : null;
      if (last is null || last.Order != run.StepOrder)
      {
        last = new StepBlock { Order = run.StepOrder };
        blocks.Add(last);
      }
      last.Runs.Add(run);
    }
    return blocks;
  }

  /// <summary>Mesa redonda tem varios agentes: o rotulo da etapa e o agente do plano.</summary>
  private static string AgentOf(StepBlock block, IReadOnlyDictionary<int, PlanStep> plan)
  {
    var agents = block.Runs.Select(r => r.AgentName).Where(a => !string.IsNullOrWhiteSpace(a))
      .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    if (agents.Count == 1) return agents[0];
    if (plan.TryGetValue(block.Order, out var step) && !string.IsNullOrWhiteSpace(step.AgentName))
      return step.AgentName;
    return agents.Count == 0 ? $"Etapa {block.Order}" : string.Join(", ", agents);
  }

  private static string StatusWithoutSuccessor(EExecutionStatus status) => status switch
  {
    EExecutionStatus.Completed => "closed",
    EExecutionStatus.Failed or EExecutionStatus.Cancelled or EExecutionStatus.Rejected => "interrupted",
    _ => "waiting",
  };

  /// <summary>Falso se algum turno nao teve o custo informado pela ferramenta; nulo se nenhum diz.</summary>
  private static bool? CostReportedOf(StepBlock block)
  {
    if (block.Runs.Any(r => r.CostReported == false)) return false;
    return block.Runs.All(r => r.CostReported == true) ? true : null;
  }

  private static string? ArtifactOf(WorkflowExecution execution, PlanStep? step, string activity)
  {
    if (step is null) return null;
    var declared = StepArtifactPath.DeclaredForAgent(step.AgentName, step.OutputArtifactPath);
    if (string.IsNullOrWhiteSpace(declared)) return null;
    var resolved = StepArtifactPath.Resolve(execution.Workspace, declared, activity, step.AgentName);
    if (step.AgentName == "CodeReviewer") return resolved;
    return resolved ?? declared.Replace("{Activity}", activity, StringComparison.OrdinalIgnoreCase);
  }
}
