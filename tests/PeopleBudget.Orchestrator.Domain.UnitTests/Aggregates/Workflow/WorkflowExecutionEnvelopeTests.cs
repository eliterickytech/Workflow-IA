using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Workflow;

/// <summary>
/// Cobre o que o envelope de transicao acrescentou ao aggregate: contagem de
/// travessia POR ARESTA (e nao global) e os campos de veredito, campos
/// estruturados e feedback no resultado de step.
/// </summary>
public class WorkflowExecutionEnvelopeTests
{
  private static WorkflowExecution NewRunningExecution()
    => WorkflowExecution.Start(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

  [Fact]
  public void RegisterEdgeTraversal_SameEdgeTwice_IncrementsSameCounter()
  {
    var execution = NewRunningExecution();
    var from = Guid.NewGuid();
    var to = Guid.NewGuid();

    Assert.Equal(1, execution.RegisterEdgeTraversal(from, to));
    Assert.Equal(2, execution.RegisterEdgeTraversal(from, to));
    Assert.Equal(2, execution.EdgeTraversalCount(from, to));
    Assert.Single(execution.LoopIterations);
  }

  /// <summary>Mesmo destino com origens diferentes: a contagem e da ARESTA, e
  /// nao do step de destino.</summary>
  [Fact]
  public void RegisterEdgeTraversal_DistinctEdges_CountSeparately()
  {
    var execution = NewRunningExecution();
    var stepA = Guid.NewGuid();
    var stepB = Guid.NewGuid();
    var target = Guid.NewGuid();

    execution.RegisterEdgeTraversal(stepA, target);
    execution.RegisterEdgeTraversal(stepA, target);
    execution.RegisterEdgeTraversal(stepB, target);

    Assert.Equal(2, execution.EdgeTraversalCount(stepA, target));
    Assert.Equal(1, execution.EdgeTraversalCount(stepB, target));
    Assert.Equal(2, execution.LoopIterations.Count);
  }

  [Fact]
  public void RegisterEdgeTraversal_FromRoot_IsTrackedAsNullOrigin()
  {
    var execution = NewRunningExecution();
    var target = Guid.NewGuid();

    execution.RegisterEdgeTraversal(null, target);

    Assert.Equal(1, execution.EdgeTraversalCount(null, target));
    Assert.Contains(execution.LoopIterations, i => i.FromStepId is null && i.ToStepId == target);
  }

  [Fact]
  public void EdgeTraversalCount_UnknownEdge_ReturnsZero()
    => Assert.Equal(0, NewRunningExecution().EdgeTraversalCount(Guid.NewGuid(), Guid.NewGuid()));

  /// <summary>O escopo do run e recriado a cada retomada. A contagem nao pode
  /// zerar, senao o limite de iteracoes do loop de qualidade nunca fecha.</summary>
  [Fact]
  public void RegisterEdgeTraversal_SurvivesApprovalPauseAndResume()
  {
    var execution = NewRunningExecution();
    var from = Guid.NewGuid();
    var to = Guid.NewGuid();

    execution.RegisterEdgeTraversal(from, to);
    execution.RegisterEdgeTraversal(from, to);

    execution.AwaitApproval("gate");
    execution.Approve("go");
    execution.Resume();

    Assert.Equal(3, execution.RegisterEdgeTraversal(from, to));
  }

  [Fact]
  public void AddStepResult_WithoutEnvelopeData_KeepsPreviousSemantics()
  {
    var execution = NewRunningExecution();

    execution.AddStepResult(AgentId.CreateNew(), "Dev", 1, 10, 0.5m, "out");

    var step = Assert.Single(execution.Steps);
    Assert.Equal(EStepVerdict.None, step.Verdict);
    Assert.Null(step.Fields);
    Assert.Null(step.Feedback);
  }

  [Fact]
  public void AddStepResult_WithEnvelopeData_PersistsVerdictFieldsAndFeedback()
  {
    var execution = NewRunningExecution();
    var fields = new Dictionary<string, IReadOnlyList<string>>
    {
      ["scope"] = new[] { "backend", "frontend" }
    };

    execution.AddStepResult(
      AgentId.CreateNew(), "Architect", 1, 10, 0.5m, "out",
      EStepVerdict.Adjust, fields, "faltou cobrir o caso de erro");

    var step = Assert.Single(execution.Steps);
    Assert.Equal(EStepVerdict.Adjust, step.Verdict);
    Assert.Equal("faltou cobrir o caso de erro", step.Feedback);
    Assert.Equal(new[] { "backend", "frontend" }, step.Fields!["scope"]);
  }
}
