using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

/// <summary>
/// Estado de Join persiste em dois lugares: a politica no step do workflow, e o
/// estado de convergencia no documento de execucao. Ambos exigem que campos
/// privados sejam mapeados; sem isso nao persistem e nao ha sintoma ate ler de
/// volta.
/// </summary>
public class WorkflowJoinSerializationTests
{
  public WorkflowJoinSerializationTests() => MongoClassMapRegistration.Register();

  [Fact]
  public void RoundTrip_JoinPolicy_SurvivesOnStep()
  {
    var workflow = WorkflowAggregate.Create(
      "wf", "desc", EWorkflowType.FullGraph, EWorkflowContext.General, Guid.NewGuid());
    var a = WorkflowStepId.CreateNew();
    var b = WorkflowStepId.CreateNew();
    var join = WorkflowStepId.CreateNew();

    workflow.ReplaceGraph(new[]
    {
      new WorkflowStepDraft(a, AgentId.CreateNew(), "A", 1, EStepType.Normal, false, 30, 0, null, null, join, null),
      new WorkflowStepDraft(b, AgentId.CreateNew(), "B", 2, EStepType.Normal, false, 30, 0, null, null, join, null),
      new WorkflowStepDraft(join, AgentId.CreateNew(), "J", 3, EStepType.Join, false, 30, 0, null, null, null, null, null, EJoinPolicy.AnyOf)
    });

    var restored = BsonSerializer.Deserialize<WorkflowAggregate>(workflow.ToBsonDocument());

    var step = restored.Steps.First(s => s.Order == 3);
    Assert.Equal(EStepType.Join, step.StepType);
    Assert.Equal(EJoinPolicy.AnyOf, step.JoinPolicy);
  }

  [Fact]
  public void RoundTrip_JoinState_SurvivesOnExecution()
  {
    var execution = WorkflowExecution.Start(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());
    var join = Guid.NewGuid();
    var fields = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
    {
      ["scope"] = new[] { "backend" }
    };

    execution.RegisterJoinArrival(join, 2, EJoinPolicy.AllOf, Guid.NewGuid(), "A", fields);

    var restored = BsonSerializer.Deserialize<WorkflowExecution>(execution.ToBsonDocument());

    var state = Assert.Single(restored.JoinStates);
    Assert.Equal(join, state.JoinStepId);
    Assert.Equal(2, state.Expected);
    Assert.Equal(1, state.Arrived);
    Assert.Equal(new[] { "backend" }, state.Fields["scope"]);
  }

  [Fact]
  public void Serialize_JoinState_UsesJoinStatesElement()
  {
    var execution = WorkflowExecution.Start(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());
    execution.RegisterJoinArrival(Guid.NewGuid(), 2, EJoinPolicy.AllOf, Guid.NewGuid(), "A", null);

    Assert.True(execution.ToBsonDocument().Contains("joinStates"));
  }

  /// <summary>Execucao gravada antes do Join existir precisa continuar
  /// carregando, com a colecao vazia.</summary>
  [Fact]
  public void Deserialize_LegacyExecutionWithoutJoinStates_YieldsEmpty()
  {
    var document = WorkflowExecution.Start(WorkflowId.CreateNew(), "s", "a", "c", new List<string>()).ToBsonDocument();
    document.Remove("joinStates");

    var restored = BsonSerializer.Deserialize<WorkflowExecution>(document);

    Assert.Empty(restored.JoinStates);
  }
}
