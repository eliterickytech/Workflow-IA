using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Workflow;

using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

/// <summary>
/// Regras das rotas no save do grafo. Rota orfa e mais de uma default sao os dois
/// erros que passariam silenciosos ate o runtime, entao morrem aqui.
/// </summary>
public class WorkflowReplaceGraphRoutesTests
{
  private static WorkflowAggregate NewWorkflow()
    => WorkflowAggregate.Create("wf", "desc", EWorkflowType.FullGraph, EWorkflowContext.General, Guid.NewGuid());

  private static WorkflowStepDraft Draft(
    WorkflowStepId id,
    int order,
    EStepType stepType = EStepType.Normal,
    IReadOnlyList<WorkflowStepRoute>? routes = null,
    string? conditionalField = null)
    => new(id, AgentId.CreateNew(), "Agent", order, stepType, false, 30, 0, conditionalField, null, null, null, routes);

  private static WorkflowStepRoute Route(
    WorkflowStepId target,
    string? field = "scope",
    EWorkflowRouteOperator op = EWorkflowRouteOperator.Contains,
    string? value = "backend",
    bool isDefault = false)
    => new(field, op, value, target, isDefault);

  [Fact]
  public void ReplaceGraph_WithRoutes_StoresThemOnTheStep()
  {
    var workflow = NewWorkflow();
    var first = WorkflowStepId.CreateNew();
    var second = WorkflowStepId.CreateNew();

    workflow.ReplaceGraph(new[]
    {
      Draft(first, 1, routes: new[] { Route(second) }),
      Draft(second, 2)
    });

    var step = workflow.Steps.First(s => s.Order == 1);
    var route = Assert.Single(step.Routes);
    Assert.Equal("scope", route.Field);
    Assert.Equal(second, route.TargetStepId);
  }

  [Fact]
  public void ReplaceGraph_RouteTargetOutsideWorkflow_Throws()
  {
    var workflow = NewWorkflow();
    var first = WorkflowStepId.CreateNew();

    var ex = Assert.Throws<DomainException>(() => workflow.ReplaceGraph(new[]
    {
      Draft(first, 1, routes: new[] { Route(WorkflowStepId.CreateNew()) })
    }));

    Assert.Contains("inexistente", ex.Message);
  }

  [Fact]
  public void ReplaceGraph_MoreThanOneDefaultRoute_Throws()
  {
    var workflow = NewWorkflow();
    var first = WorkflowStepId.CreateNew();
    var second = WorkflowStepId.CreateNew();

    var ex = Assert.Throws<DomainException>(() => workflow.ReplaceGraph(new[]
    {
      Draft(first, 1, routes: new[]
      {
        Route(second, field: null, isDefault: true),
        Route(second, field: null, isDefault: true)
      }),
      Draft(second, 2)
    }));

    Assert.Contains("mais de uma rota default", ex.Message);
  }

  [Fact]
  public void ReplaceGraph_NonDefaultRouteWithoutField_Throws()
  {
    var workflow = NewWorkflow();
    var first = WorkflowStepId.CreateNew();
    var second = WorkflowStepId.CreateNew();

    var ex = Assert.Throws<DomainException>(() => workflow.ReplaceGraph(new[]
    {
      Draft(first, 1, routes: new[] { Route(second, field: null) }),
      Draft(second, 2)
    }));

    Assert.Contains("exige um campo", ex.Message);
  }

  [Fact]
  public void ReplaceGraph_ComparingOperatorWithoutValue_Throws()
  {
    var workflow = NewWorkflow();
    var first = WorkflowStepId.CreateNew();
    var second = WorkflowStepId.CreateNew();

    var ex = Assert.Throws<DomainException>(() => workflow.ReplaceGraph(new[]
    {
      Draft(first, 1, routes: new[] { Route(second, op: EWorkflowRouteOperator.Equals, value: null) }),
      Draft(second, 2)
    }));

    Assert.Contains("valor de comparacao", ex.Message);
  }

  [Fact]
  public void ReplaceGraph_ExistsOperatorWithoutValue_IsAccepted()
  {
    var workflow = NewWorkflow();
    var first = WorkflowStepId.CreateNew();
    var second = WorkflowStepId.CreateNew();

    workflow.ReplaceGraph(new[]
    {
      Draft(first, 1, routes: new[] { Route(second, op: EWorkflowRouteOperator.Exists, value: null) }),
      Draft(second, 2)
    });

    Assert.Single(workflow.Steps.First(s => s.Order == 1).Routes);
  }

  [Fact]
  public void ReplaceGraph_ConditionalRouteWithoutRoutes_Throws()
  {
    var workflow = NewWorkflow();
    var first = WorkflowStepId.CreateNew();

    var ex = Assert.Throws<DomainException>(() => workflow.ReplaceGraph(new[]
    {
      Draft(first, 1, EStepType.ConditionalRoute, conditionalField: "scope")
    }));

    Assert.Contains("ao menos uma rota", ex.Message);
  }

  /// <summary>Grafo antigo, sem rotas, continua valido e sem rota nenhuma — e o
  /// que garante que workflows gravados antes disso executem sem migracao.</summary>
  [Fact]
  public void ReplaceGraph_WithoutRoutes_KeepsStepsRouteless()
  {
    var workflow = NewWorkflow();
    var first = WorkflowStepId.CreateNew();
    var second = WorkflowStepId.CreateNew();

    workflow.ReplaceGraph(new[] { Draft(first, 1), Draft(second, 2) });

    Assert.All(workflow.Steps, step => Assert.Empty(step.Routes));
  }

  [Fact]
  public void ReplaceGraph_IsAtomic_InvalidRouteLeavesPreviousGraphIntact()
  {
    var workflow = NewWorkflow();
    var first = WorkflowStepId.CreateNew();
    workflow.ReplaceGraph(new[] { Draft(first, 1) });

    Assert.Throws<DomainException>(() => workflow.ReplaceGraph(new[]
    {
      Draft(WorkflowStepId.CreateNew(), 1, routes: new[] { Route(WorkflowStepId.CreateNew()) })
    }));

    Assert.Equal(first, Assert.Single(workflow.Steps).Id);
  }
}
