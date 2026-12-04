using System.Reflection;
using System.Runtime.CompilerServices;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;
using WorkflowStepAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowStep;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Executors;

// Helper compartilhado: o construtor de WorkflowStep e `internal` e a API publica
// (Workflow.AddStep) so seta Order/RequiresApproval/Timeout. Para exercitar
// StepType/MaxRetries/OutputArtifactPath montamos os steps via reflection.
// Arestas do grafo (por stepId desde a unificacao MAF) sao declaradas por ORDER
// nos parametros — legibilidade dos testes — e resolvidas para stepId dentro de
// WorkflowWith via a API publica Workflow.SetStepTransitions.
public static class WorkflowStepReflectionFactory
{
  private sealed record PendingEdges(int? SuccessOrder, int? FailureOrder);

  /// <summary>Rota declarada por ORDER do step alvo, resolvida para stepId em
  /// WorkflowWith. Espelha o esquema de PendingEdges.</summary>
  public sealed record RouteSpec(
    string? Field,
    EWorkflowRouteOperator Operator,
    string? Value,
    int TargetOrder,
    bool IsDefault = false,
    EStepVerdict? Verdict = null,
    int MaxIterations = 0);

  private sealed record PendingRoutes(IReadOnlyList<RouteSpec> Routes);

  private sealed record BoxedJoinPolicy(EJoinPolicy Policy);

  private static readonly ConditionalWeakTable<WorkflowStepAggregate, PendingEdges> Pending = new();

  private static readonly ConditionalWeakTable<WorkflowStepAggregate, PendingRoutes> PendingRouteSpecs = new();

  private static readonly ConditionalWeakTable<WorkflowStepAggregate, BoxedJoinPolicy> PendingJoinPolicies = new();

  private static readonly ConstructorInfo StepCtor = typeof(WorkflowStepAggregate).GetConstructor(
    BindingFlags.Instance | BindingFlags.NonPublic,
    binder: null,
    new[]
    {
      typeof(WorkflowStepId), typeof(WorkflowId), typeof(AgentId), typeof(string),
      typeof(int), typeof(bool), typeof(int), typeof(EStepType), typeof(string),
      typeof(string), typeof(WorkflowStepId), typeof(WorkflowStepId), typeof(int)
    },
    modifiers: null)
    ?? throw new InvalidOperationException("Construtor interno de WorkflowStep nao encontrado.");

  public static WorkflowStepAggregate CreateStep(
    int order,
    AgentId agentId,
    string agentName = "Agent",
    bool requiresApproval = false,
    EStepType stepType = EStepType.Normal,
    string? outputArtifactPath = null,
    int? nextStepOnSuccess = null,
    int? nextStepOnFailure = null,
    int maxRetries = 0,
    int timeoutMinutes = 30,
    IReadOnlyList<RouteSpec>? routes = null,
    EJoinPolicy? joinPolicy = null)
  {
    var step = (WorkflowStepAggregate)StepCtor.Invoke(new object?[]
    {
      WorkflowStepId.CreateNew(),
      WorkflowId.CreateNew(),
      agentId,
      agentName,
      order,
      requiresApproval,
      timeoutMinutes,
      stepType,
      outputArtifactPath,
      null,
      null,
      null,
      maxRetries
    });

    if (nextStepOnSuccess is not null || nextStepOnFailure is not null)
      Pending.Add(step, new PendingEdges(nextStepOnSuccess, nextStepOnFailure));

    if (routes is { Count: > 0 })
      PendingRouteSpecs.Add(step, new PendingRoutes(routes));

    if (joinPolicy is not null)
      PendingJoinPolicies.Add(step, new BoxedJoinPolicy(joinPolicy.Value));

    return step;
  }

  public static WorkflowAggregate WorkflowWith(EWorkflowType type, params WorkflowStepAggregate[] steps)
  {
    var workflow = WorkflowAggregate.Create(
      "wf", "desc", type, EWorkflowContext.General, Guid.NewGuid());

    var field = typeof(WorkflowAggregate).GetField("_steps", BindingFlags.Instance | BindingFlags.NonPublic)
      ?? throw new InvalidOperationException("Campo _steps de Workflow nao encontrado.");

    var list = (List<WorkflowStepAggregate>)field.GetValue(workflow)!;
    list.AddRange(steps);

    // Resolve as arestas declaradas por order para stepId via API publica.
    foreach (var step in steps)
    {
      if (!Pending.TryGetValue(step, out var edges))
        continue;

      var successId = edges.SuccessOrder is not null
        ? steps.First(s => s.Order == edges.SuccessOrder).Id
        : null;
      var failureId = edges.FailureOrder is not null
        ? steps.First(s => s.Order == edges.FailureOrder).Id
        : null;

      workflow.SetStepTransitions(step.Id, successId, failureId);
      Pending.Remove(step);
    }

    var setRoutes = typeof(WorkflowStepAggregate).GetMethod(
      "SetRoutes", BindingFlags.Instance | BindingFlags.NonPublic)
      ?? throw new InvalidOperationException("Metodo interno SetRoutes de WorkflowStep nao encontrado.");

    foreach (var step in steps)
    {
      if (!PendingRouteSpecs.TryGetValue(step, out var pending))
        continue;

      var routes = pending.Routes
        .Select(spec => new WorkflowStepRoute(
          spec.Field,
          spec.Operator,
          spec.Value,
          steps.First(s => s.Order == spec.TargetOrder).Id,
          spec.IsDefault,
          spec.Verdict,
          spec.MaxIterations))
        .ToList();

      setRoutes.Invoke(step, new object?[] { routes });
      PendingRouteSpecs.Remove(step);
    }

    var setJoinPolicy = typeof(WorkflowStepAggregate).GetMethod(
      "SetJoinPolicy", BindingFlags.Instance | BindingFlags.NonPublic)
      ?? throw new InvalidOperationException("Metodo interno SetJoinPolicy de WorkflowStep nao encontrado.");

    foreach (var step in steps)
    {
      if (!PendingJoinPolicies.TryGetValue(step, out var boxed))
        continue;

      setJoinPolicy.Invoke(step, new object?[] { boxed.Policy });
      PendingJoinPolicies.Remove(step);
    }

    return workflow;
  }
}
