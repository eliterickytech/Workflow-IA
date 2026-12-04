using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

/// <summary>
/// Os campos de loop de qualidade da rota (Verdict, MaxIterations) entram no
/// mesmo backing field ja mapeado das rotas; round-trip confirma que persistem.
/// </summary>
public class WorkflowStepRouteVerdictSerializationTests
{
  public WorkflowStepRouteVerdictSerializationTests() => MongoClassMapRegistration.Register();

  [Fact]
  public void RoundTrip_VerdictAndMaxIterations_Survive()
  {
    var workflow = WorkflowAggregate.Create(
      "wf", "desc", EWorkflowType.FullGraph, EWorkflowContext.General, Guid.NewGuid());

    var target = WorkflowStepId.CreateNew();
    var verificador = WorkflowStepId.CreateNew();

    workflow.ReplaceGraph(new[]
    {
      new WorkflowStepDraft(target, AgentId.CreateNew(), "Dev", 1, EStepType.Normal, false, 30, 0, null, null, verificador, null),
      new WorkflowStepDraft(
        verificador, AgentId.CreateNew(), "QA", 2, EStepType.Normal, false, 30, 0, null, null, null, null,
        new[]
        {
          new WorkflowStepRoute(null, EWorkflowRouteOperator.Equals, null, target, Verdict: EStepVerdict.Adjust, MaxIterations: 4),
          new WorkflowStepRoute(null, EWorkflowRouteOperator.Equals, null, target, Verdict: EStepVerdict.Delivered)
        })
    });

    var restored = BsonSerializer.Deserialize<WorkflowAggregate>(workflow.ToBsonDocument());

    var routes = restored.Steps.First(s => s.Order == 2).Routes.ToList();
    var adjust = routes.First(r => r.Verdict == EStepVerdict.Adjust);
    Assert.Equal(4, adjust.MaxIterations);
    Assert.True(adjust.IsVerdictRoute);
    Assert.Contains(routes, r => r.Verdict == EStepVerdict.Delivered);
  }

  /// <summary>Rota gravada antes dos campos de veredito desserializa com Verdict
  /// nulo e MaxIterations zero — comportamento de rota de campo comum.</summary>
  [Fact]
  public void RoundTrip_FieldRoute_HasNoVerdictAndNoCap()
  {
    var workflow = WorkflowAggregate.Create(
      "wf", "desc", EWorkflowType.FullGraph, EWorkflowContext.General, Guid.NewGuid());
    var a = WorkflowStepId.CreateNew();
    var b = WorkflowStepId.CreateNew();

    workflow.ReplaceGraph(new[]
    {
      new WorkflowStepDraft(
        a, AgentId.CreateNew(), "A", 1, EStepType.Normal, false, 30, 0, null, null, null, null,
        new[] { new WorkflowStepRoute("scope", EWorkflowRouteOperator.Contains, "backend", b) }),
      new WorkflowStepDraft(b, AgentId.CreateNew(), "B", 2, EStepType.Normal, false, 30, 0, null, null, null, null)
    });

    var restored = BsonSerializer.Deserialize<WorkflowAggregate>(workflow.ToBsonDocument());

    var route = restored.Steps.First(s => s.Order == 1).Routes.Single();
    Assert.Null(route.Verdict);
    Assert.Equal(0, route.MaxIterations);
    Assert.False(route.IsVerdictRoute);
  }
}
