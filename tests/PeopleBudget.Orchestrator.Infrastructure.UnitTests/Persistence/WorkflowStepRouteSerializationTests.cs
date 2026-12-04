using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

/// <summary>
/// `WorkflowStep` era AutoMap puro. As rotas entram por backing field privado,
/// que o AutoMap NAO cobre — sem MapField explicito elas simplesmente nao
/// persistem, e sem sintoma ate alguem ler de volta.
/// </summary>
public class WorkflowStepRouteSerializationTests
{
  public WorkflowStepRouteSerializationTests() => MongoClassMapRegistration.Register();

  private static WorkflowAggregate WorkflowWithRoutes(out WorkflowStepId target)
  {
    var workflow = WorkflowAggregate.Create(
      "wf", "desc", EWorkflowType.FullGraph, EWorkflowContext.General, Guid.NewGuid());

    var first = WorkflowStepId.CreateNew();
    target = WorkflowStepId.CreateNew();
    var second = target;

    workflow.ReplaceGraph(new[]
    {
      new WorkflowStepDraft(
        first, AgentId.CreateNew(), "Architect", 1, EStepType.Normal, false, 30, 0, null, null, null, null,
        new[]
        {
          new WorkflowStepRoute("scope", EWorkflowRouteOperator.Contains, "backend", second),
          new WorkflowStepRoute(null, EWorkflowRouteOperator.Equals, null, second, IsDefault: true)
        }),
      new WorkflowStepDraft(
        second, AgentId.CreateNew(), "Dev", 2, EStepType.Normal, false, 30, 0, null, null, null, null)
    });

    return workflow;
  }

  [Fact]
  public void RoundTrip_Routes_SurviveSerialization()
  {
    var workflow = WorkflowWithRoutes(out var target);

    var restored = BsonSerializer.Deserialize<WorkflowAggregate>(workflow.ToBsonDocument());

    var step = restored.Steps.First(s => s.Order == 1);
    Assert.Equal(2, step.Routes.Count);

    var conditional = step.Routes.First(r => !r.IsDefault);
    Assert.Equal("scope", conditional.Field);
    Assert.Equal(EWorkflowRouteOperator.Contains, conditional.Operator);
    Assert.Equal("backend", conditional.Value);
    Assert.Equal(target, conditional.TargetStepId);

    Assert.Single(step.Routes.Where(r => r.IsDefault));
  }

  [Fact]
  public void Serialize_Routes_UseRoutesElementInsideStep()
  {
    var document = WorkflowWithRoutes(out _).ToBsonDocument();

    var steps = document["steps"].AsBsonArray;
    Assert.True(steps[0].AsBsonDocument.Contains("routes"));
  }

  /// <summary>Step gravado antes das rotas existirem precisa continuar
  /// carregando, com colecao vazia.</summary>
  [Fact]
  public void Deserialize_LegacyStepWithoutRoutes_YieldsEmptyCollection()
  {
    var document = WorkflowWithRoutes(out _).ToBsonDocument();
    foreach (var step in document["steps"].AsBsonArray)
      step.AsBsonDocument.Remove("routes");

    var restored = BsonSerializer.Deserialize<WorkflowAggregate>(document);

    Assert.All(restored.Steps, step => Assert.Empty(step.Routes));
  }

  /// <summary>As arestas legadas continuam persistindo ao lado das rotas: e o
  /// que sustenta a precedencia "sem rotas, vale NextStepIdOnSuccess".</summary>
  [Fact]
  public void RoundTrip_LegacyEdges_StillPersistAlongsideRoutes()
  {
    var workflow = WorkflowAggregate.Create(
      "wf", "desc", EWorkflowType.FullGraph, EWorkflowContext.General, Guid.NewGuid());
    var first = WorkflowStepId.CreateNew();
    var second = WorkflowStepId.CreateNew();

    workflow.ReplaceGraph(new[]
    {
      new WorkflowStepDraft(
        first, AgentId.CreateNew(), "A", 1, EStepType.Normal, false, 30, 0, null, null, second, null),
      new WorkflowStepDraft(
        second, AgentId.CreateNew(), "B", 2, EStepType.Normal, false, 30, 0, null, null, null, null)
    });

    var restored = BsonSerializer.Deserialize<WorkflowAggregate>(workflow.ToBsonDocument());

    var step = restored.Steps.First(s => s.Order == 1);
    Assert.Equal(second, step.NextStepIdOnSuccess);
    Assert.Empty(step.Routes);
  }
}
