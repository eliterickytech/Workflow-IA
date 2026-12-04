using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Workflow;

using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

/// <summary>
/// Regras do Join no save do grafo. Grau de ENTRADA nao existia no dominio
/// (tudo olhava saidas); estes testes cobrem a inversao do grafo para o Join.
/// </summary>
public class WorkflowReplaceGraphJoinTests
{
  private static WorkflowAggregate NewWorkflow()
    => WorkflowAggregate.Create("wf", "desc", EWorkflowType.FullGraph, EWorkflowContext.General, Guid.NewGuid());

  private static WorkflowStepDraft Draft(
    WorkflowStepId id,
    int order,
    EStepType stepType = EStepType.Normal,
    WorkflowStepId? onSuccess = null,
    EJoinPolicy? joinPolicy = null)
    => new(id, AgentId.CreateNew(), "Agent", order, stepType, false, 30, 0, null, null, onSuccess, null, null, joinPolicy);

  [Fact]
  public void Join_WithTwoInboundEdges_IsAccepted()
  {
    var workflow = NewWorkflow();
    var a = WorkflowStepId.CreateNew();
    var b = WorkflowStepId.CreateNew();
    var join = WorkflowStepId.CreateNew();

    workflow.ReplaceGraph(new[]
    {
      Draft(a, 1, onSuccess: join),
      Draft(b, 2, onSuccess: join),
      Draft(join, 3, EStepType.Join, joinPolicy: EJoinPolicy.AllOf)
    });

    var step = workflow.Steps.First(s => s.Order == 3);
    Assert.Equal(EStepType.Join, step.StepType);
    Assert.Equal(EJoinPolicy.AllOf, step.JoinPolicy);
  }

  [Fact]
  public void Join_WithOnlyOneInboundEdge_Throws()
  {
    var workflow = NewWorkflow();
    var a = WorkflowStepId.CreateNew();
    var join = WorkflowStepId.CreateNew();

    var ex = Assert.Throws<DomainException>(() => workflow.ReplaceGraph(new[]
    {
      Draft(a, 1, onSuccess: join),
      Draft(join, 2, EStepType.Join, joinPolicy: EJoinPolicy.AllOf)
    }));

    Assert.Contains("duas arestas de entrada", ex.Message);
  }

  [Fact]
  public void Join_CountsRouteTargetsAsInboundEdges()
  {
    var workflow = NewWorkflow();
    var fork = WorkflowStepId.CreateNew();
    var join = WorkflowStepId.CreateNew();

    workflow.ReplaceGraph(new[]
    {
      new WorkflowStepDraft(
        fork, AgentId.CreateNew(), "Fork", 1, EStepType.ConditionalRoute, false, 30, 0, "scope", null, null, null,
        new[]
        {
          new WorkflowStepRoute("scope", EWorkflowRouteOperator.Contains, "backend", join),
          new WorkflowStepRoute("scope", EWorkflowRouteOperator.Contains, "frontend", join)
        }),
      Draft(join, 2, EStepType.Join, joinPolicy: EJoinPolicy.AllOf)
    });

    Assert.Equal(EStepType.Join, workflow.Steps.First(s => s.Order == 2).StepType);
  }

  [Fact]
  public void Join_WithoutPolicy_DefaultsToAllOf()
  {
    var workflow = NewWorkflow();
    var a = WorkflowStepId.CreateNew();
    var b = WorkflowStepId.CreateNew();
    var join = WorkflowStepId.CreateNew();

    workflow.ReplaceGraph(new[]
    {
      Draft(a, 1, onSuccess: join),
      Draft(b, 2, onSuccess: join),
      Draft(join, 3, EStepType.Join)
    });

    Assert.Equal(EJoinPolicy.AllOf, workflow.Steps.First(s => s.Order == 3).JoinPolicy);
  }

  /// <summary>Step comum nao carrega politica de join, mesmo que uma seja
  /// enviada por engano.</summary>
  [Fact]
  public void NonJoinStep_HasNullJoinPolicy()
  {
    var workflow = NewWorkflow();
    var a = WorkflowStepId.CreateNew();
    var b = WorkflowStepId.CreateNew();

    workflow.ReplaceGraph(new[]
    {
      Draft(a, 1, joinPolicy: EJoinPolicy.AnyOf),
      Draft(b, 2)
    });

    Assert.Null(workflow.Steps.First(s => s.Order == 1).JoinPolicy);
  }
}
