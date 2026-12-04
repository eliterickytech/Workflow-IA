using Microsoft.Agents.AI.Workflows;
using Microsoft.Agents.AI.Workflows.Reflection;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using WorkflowStepAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowStep;
using MafWorkflow = Microsoft.Agents.AI.Workflows.Workflow;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Maf;

/// <summary>
/// Traduz o Workflow do dominio (steps + arestas por stepId) para um grafo MAF
/// (WorkflowBuilder: nodes + edges condicionais).
///
/// Semantica de roteamento no SUCESSO, em ordem de precedencia:
///   1. step com rotas -> uma aresta por rota, avaliada sobre os campos
///      estruturados do envelope; a rota default so dispara quando nenhuma
///      outra casa;
///   2. step sem rotas -> NextStepIdOnSuccess ?? proximo step por Order.
/// A regra 2 e o comportamento anterior intacto, e e o que faz workflows
/// gravados antes das rotas executarem sem migracao de dado.
///
/// Na FALHA nada mudou: NextStepIdOnFailure ?? terminal (WorkflowHalt de falha
/// no no). Falha tecnica e ortogonal a decisao de negocio, entao continua com
/// aresta propria.
///
/// Todo workflow e um grafo — a cadeia linear e o caso sem arestas explicitas.
/// </summary>
public static class MafWorkflowDefinitionBuilder
{
  public static List<int> HumanHandoffTargets(Domain.Aggregates.Workflow.Workflow workflow,
    WorkflowStepAggregate step, IReadOnlyDictionary<string, IReadOnlyList<string>>? fields)
    => Domain.Aggregates.Workflow.WorkflowHandoffPolicy.Targets(workflow, step, fields);
  /// <summary>
  /// Monta o grafo. <paramref name="startAtStep"/> e o passo por onde a execucao entra na
  /// RETOMADA — a ordem que a rota escolheu antes de o gate parar o grafo (RIC-227).
  ///
  /// <para>Quando nao vem (execucao nova, ou anterior ao campo), vale o historico: entra pelo
  /// primeiro passo com ordem maior que <paramref name="startAfterStep"/>. Deduzir por ordem
  /// e o que descartava a decisao de rota a cada gate.</para>
  /// </summary>
  public static MafWorkflow? Build(MafStepRunScope scope, int startAfterStep, int? startAtStep = null, IReadOnlyList<int>? startAtSteps = null)
  {
    var orderedSteps = scope.Workflow.Steps.OrderBy(step => step.Order).ToList();

    var startStep = startAtStep is int chosen
      ? orderedSteps.FirstOrDefault(step => step.Order == chosen)
      : null;

    startStep ??= orderedSteps.FirstOrDefault(step => step.Order > startAfterStep);
    if (startStep is null)
      return null;

    var stepsById = new Dictionary<WorkflowStepId, WorkflowStepAggregate>();
    foreach (var step in orderedSteps)
      stepsById[step.Id] = step;

    var successEdges = new Dictionary<WorkflowStepAggregate, List<SuccessEdge>>();
    var failureTargets = new Dictionary<WorkflowStepAggregate, WorkflowStepAggregate?>();

    foreach (var step in orderedSteps)
    {
      successEdges[step] = BuildSuccessEdges(step, orderedSteps, stepsById);

      failureTargets[step] = step.NextStepIdOnFailure is not null
        ? orderedSteps.FirstOrDefault(s => s.Id == step.NextStepIdOnFailure)
        : null;
    }

    var nodes = orderedSteps.ToDictionary(
      step => step,
      step =>
      {
        var edges = successEdges[step];
        var conditional = step.Routes.Where(route => !route.IsDefault).ToList();

        return new MafStepExecutor(
          scope,
          step,
          hasSuccessTarget: edges.Count > 0,
          hasFailureTarget: failureTargets[step] is not null,
          anyConditionalRouteMatches: conditional.Count == 0
            ? null
            : transition => conditional.Exists(route => route.Matches(transition.Fields, transition.Verdict)));
      });

    var entries = startAtSteps is { Count: > 1 }
      ? orderedSteps.Where(s => startAtSteps.Contains(s.Order)).ToList() : [startStep];
    var dispatch = entries.Count > 1 ? new ResumeFanOut() : null;
    var builder = dispatch is null ? new WorkflowBuilder(nodes[startStep]) : new WorkflowBuilder(dispatch);
    if (dispatch is not null)
      foreach (var entry in entries) builder.AddEdge<StepTransition>(dispatch, nodes[entry], condition: _ => true);

    foreach (var step in orderedSteps)
    {
      foreach (var edge in successEdges[step])
      {
        var predicate = edge.Predicate;
        builder.AddEdge<StepTransition>(
          nodes[step], nodes[edge.Target], condition: transition => predicate(transition));
      }

      if (failureTargets[step] is { } failureTarget)
        builder.AddEdge<StepTransition>(
          nodes[step], nodes[failureTarget], condition: transition => !transition.Success);
    }

    builder.WithOutputFrom(nodes.Values.Select(node => (ExecutorBinding)node).ToArray());

    return builder.Build(validateOrphans: false);
  }

  /// <summary>Entrada de retomada sem agente: dispara somente os ramos aprovados.</summary>
  private sealed class ResumeFanOut() : ReflectingExecutor<ResumeFanOut>("resume-approved-branches"), IMessageHandler<StepTransition, object?>
  {
    public async ValueTask<object?> HandleAsync(StepTransition message, IWorkflowContext context, CancellationToken ct)
    {
      await context.SendMessageAsync(message);
      return null;
    }
  }

  /// <summary>Aresta do caminho de sucesso, com o predicado ja fechado sobre a
  /// rota que a originou.</summary>
  private sealed record SuccessEdge(WorkflowStepAggregate Target, Func<StepTransition, bool> Predicate);

  private static List<SuccessEdge> BuildSuccessEdges(
    WorkflowStepAggregate step,
    List<WorkflowStepAggregate> orderedSteps,
    Dictionary<WorkflowStepId, WorkflowStepAggregate> stepsById)
  {
    var edges = new List<SuccessEdge>();

    if (step.Routes.Count == 0)
    {
      var legacyTarget = step.NextStepIdOnSuccess is not null
        ? orderedSteps.FirstOrDefault(s => s.Id == step.NextStepIdOnSuccess)
        : orderedSteps.FirstOrDefault(s => s.Order > step.Order);

      if (legacyTarget is not null)
        edges.Add(new SuccessEdge(legacyTarget, transition => transition.Success));

      return edges;
    }

    var conditional = step.Routes.Where(route => !route.IsDefault).ToList();

    foreach (var route in conditional)
    {
      if (!stepsById.TryGetValue(route.TargetStepId, out var target))
        continue;

      edges.Add(new SuccessEdge(
        target,
        transition => transition.Success && route.Matches(transition.Fields, transition.Verdict)));
    }

    var defaultRoute = step.Routes.FirstOrDefault(route => route.IsDefault);
    WorkflowStepAggregate? fallbackTarget = null;

    if (defaultRoute is not null)
      stepsById.TryGetValue(defaultRoute.TargetStepId, out fallbackTarget);

    fallbackTarget ??= orderedSteps.FirstOrDefault(s => s.Order > step.Order);

    if (fallbackTarget is not null)
    {
      edges.Add(new SuccessEdge(
        fallbackTarget,
        transition => transition.Success && !conditional.Any(route => route.Matches(transition.Fields, transition.Verdict))));
    }

    return edges;
  }
}
