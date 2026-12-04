using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

/// <summary>
/// A RIC-131 acrescentou topologia (StepId + rotas + arestas) ao snapshot do
/// plano. Campos novos num tipo embutido precisam persistir; sem round-trip o
/// grafo da tela viria vazio e sem sintoma ate alguem ler de volta.
/// </summary>
public class ExecutionPlannedTopologySerializationTests
{
  public ExecutionPlannedTopologySerializationTests() => MongoClassMapRegistration.Register();

  private static WorkflowAggregate WorkflowWithRoutedGraph(out WorkflowStepId fork, out WorkflowStepId target)
  {
    var workflow = WorkflowAggregate.Create(
      "wf", "desc", EWorkflowType.FullGraph, EWorkflowContext.General, Guid.NewGuid());
    fork = WorkflowStepId.CreateNew();
    target = WorkflowStepId.CreateNew();
    var second = WorkflowStepId.CreateNew();
    var join = WorkflowStepId.CreateNew();
    var f = fork;
    var t = target;
    var b = second;
    var j = join;

    workflow.ReplaceGraph(new[]
    {
      new WorkflowStepDraft(
        f, AgentId.CreateNew(), "Architect", 1, EStepType.ConditionalRoute, false, 30, 0, "scope", null, null, t,
        new[]
        {
          new WorkflowStepRoute("scope", EWorkflowRouteOperator.Contains, "backend", t),
          new WorkflowStepRoute(null, EWorkflowRouteOperator.Equals, null, b, Verdict: EStepVerdict.Adjust, MaxIterations: 3),
        }),
      new WorkflowStepDraft(t, AgentId.CreateNew(), "Dev", 2, EStepType.Normal, false, 30, 0, null, null, j, null),
      new WorkflowStepDraft(b, AgentId.CreateNew(), "Fe", 3, EStepType.Normal, false, 30, 0, null, null, j, null),
      new WorkflowStepDraft(j, AgentId.CreateNew(), "J", 4, EStepType.Join, false, 30, 0, null, null, null, null, null, EJoinPolicy.AllOf),
    });

    return workflow;
  }

  [Fact]
  public void RoundTrip_PlannedTopology_Survives()
  {
    var workflow = WorkflowWithRoutedGraph(out var fork, out var target);
    var execution = WorkflowExecution.Start(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());
    execution.SnapshotPlan(workflow.Steps);

    var restored = BsonSerializer.Deserialize<WorkflowExecution>(execution.ToBsonDocument());

    var forkStep = restored.PlannedSteps.First(p => p.Order == 1);
    Assert.Equal(fork.Value, forkStep.StepId);
    Assert.Equal("ConditionalRoute", forkStep.StepType);
    Assert.Equal("scope", forkStep.ConditionalField);
    Assert.Equal(target.Value, forkStep.NextStepIdOnFailure);
    Assert.Equal(2, forkStep.Routes.Count);

    var fieldRoute = forkStep.Routes.First(r => r.Verdict is null);
    Assert.Equal("scope", fieldRoute.Field);
    Assert.Equal("Contains", fieldRoute.Operator);
    Assert.Equal("backend", fieldRoute.Value);
    Assert.Equal(target.Value, fieldRoute.TargetStepId);

    var verdictRoute = forkStep.Routes.First(r => r.Verdict is not null);
    Assert.Equal("Adjust", verdictRoute.Verdict);
    Assert.Equal(3, verdictRoute.MaxIterations);

    var joinStep = restored.PlannedSteps.First(p => p.Order == 4);
    Assert.Equal("AllOf", joinStep.JoinPolicy);
  }

  /// <summary>Snapshot gravado antes da RIC-131 (sem topologia) desserializa com
  /// StepId vazio e rotas vazias — a tela degrada para lista, nao quebra.</summary>
  [Fact]
  public void Deserialize_LegacyPlannedWithoutTopology_YieldsEmptyRoutes()
  {
    var workflow = WorkflowWithRoutedGraph(out _, out _);
    var execution = WorkflowExecution.Start(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());
    execution.SnapshotPlan(workflow.Steps);

    var document = execution.ToBsonDocument();
    foreach (var planned in document["plannedSteps"].AsBsonArray)
    {
      var doc = planned.AsBsonDocument;
      doc.Remove("stepId");
      doc.Remove("routes");
      doc.Remove("conditionalField");
      doc.Remove("nextStepIdOnFailure");
      doc.Remove("joinPolicy");
    }

    var restored = BsonSerializer.Deserialize<WorkflowExecution>(document);

    var step = restored.PlannedSteps.First(p => p.Order == 1);
    Assert.Equal(Guid.Empty, step.StepId);
    Assert.Empty(step.Routes);
  }
}
