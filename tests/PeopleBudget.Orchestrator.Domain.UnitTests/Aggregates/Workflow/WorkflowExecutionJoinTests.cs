using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Workflow;

/// <summary>
/// Coordenacao de convergencia no aggregate. A rodada acumula chegadas, funde os
/// envelopes e zera ao completar — e o reset por rodada que torna o Join
/// reentrante em loop.
/// </summary>
public class WorkflowExecutionJoinTests
{
  private static WorkflowExecution NewExecution()
    => WorkflowExecution.Start(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

  private static Dictionary<string, IReadOnlyList<string>> Scope(params string[] values)
    => new(StringComparer.OrdinalIgnoreCase) { ["scope"] = values };

  [Fact]
  public void AllOf_WaitsForEveryBranchThenEmitsOnce()
  {
    var execution = NewExecution();
    var join = Guid.NewGuid();
    var branchA = Guid.NewGuid();
    var branchB = Guid.NewGuid();

    var first = execution.RegisterJoinArrival(join, 2, EJoinPolicy.AllOf, branchA, "A", Scope("backend"));
    Assert.False(first.ShouldEmit);

    var second = execution.RegisterJoinArrival(join, 2, EJoinPolicy.AllOf, branchB, "B", Scope("frontend"));
    Assert.True(second.ShouldEmit);
    Assert.Equal(new[] { "backend", "frontend" }, second.MergedFields!["scope"]);
    Assert.Contains("A", second.MergedOutput);
    Assert.Contains("B", second.MergedOutput);
  }

  /// <summary>Skip: o fork casou uma rota so, carimbou 1, e o Join segue na
  /// primeira sem esperar o ramo que nunca vem.</summary>
  [Fact]
  public void AllOf_WithExpectedOne_EmitsImmediately()
  {
    var execution = NewExecution();
    var result = execution.RegisterJoinArrival(Guid.NewGuid(), 1, EJoinPolicy.AllOf, Guid.NewGuid(), "only", Scope("frontend"));

    Assert.True(result.ShouldEmit);
    Assert.Equal(new[] { "frontend" }, result.MergedFields!["scope"]);
  }

  [Fact]
  public void AnyOf_EmitsOnFirstAndSwallowsTheRest()
  {
    var execution = NewExecution();
    var join = Guid.NewGuid();

    var first = execution.RegisterJoinArrival(join, 2, EJoinPolicy.AnyOf, Guid.NewGuid(), "A", Scope("backend"));
    Assert.True(first.ShouldEmit);

    var second = execution.RegisterJoinArrival(join, 2, EJoinPolicy.AnyOf, Guid.NewGuid(), "B", Scope("frontend"));
    Assert.False(second.ShouldEmit);
  }

  /// <summary>Duas rodadas (como num loop): a segunda comeca zerada, sem herdar
  /// as chegadas nem os campos da primeira.</summary>
  [Fact]
  public void AllOf_ResetsBetweenRounds()
  {
    var execution = NewExecution();
    var join = Guid.NewGuid();

    execution.RegisterJoinArrival(join, 2, EJoinPolicy.AllOf, Guid.NewGuid(), "A1", Scope("backend"));
    var closeFirst = execution.RegisterJoinArrival(join, 2, EJoinPolicy.AllOf, Guid.NewGuid(), "B1", Scope("frontend"));
    Assert.True(closeFirst.ShouldEmit);

    var openSecond = execution.RegisterJoinArrival(join, 2, EJoinPolicy.AllOf, Guid.NewGuid(), "A2", Scope("backend"));
    Assert.False(openSecond.ShouldEmit);

    var closeSecond = execution.RegisterJoinArrival(join, 2, EJoinPolicy.AllOf, Guid.NewGuid(), "B2", Scope("mobile"));
    Assert.True(closeSecond.ShouldEmit);
    Assert.DoesNotContain("A1", closeSecond.MergedOutput);
    Assert.Equal(new[] { "backend", "mobile" }, closeSecond.MergedFields!["scope"]);
  }

  [Fact]
  public void Merge_UnionsRepeatedFieldValuesWithoutDuplicates()
  {
    var execution = NewExecution();
    var join = Guid.NewGuid();

    execution.RegisterJoinArrival(join, 2, EJoinPolicy.AllOf, Guid.NewGuid(), "A", Scope("backend", "shared"));
    var result = execution.RegisterJoinArrival(join, 2, EJoinPolicy.AllOf, Guid.NewGuid(), "B", Scope("SHARED", "frontend"));

    Assert.Equal(new[] { "backend", "shared", "frontend" }, result.MergedFields!["scope"]);
  }

  [Fact]
  public void DistinctJoins_DoNotShareState()
  {
    var execution = NewExecution();
    var joinX = Guid.NewGuid();
    var joinY = Guid.NewGuid();

    Assert.False(execution.RegisterJoinArrival(joinX, 2, EJoinPolicy.AllOf, Guid.NewGuid(), "x", null).ShouldEmit);
    Assert.False(execution.RegisterJoinArrival(joinY, 2, EJoinPolicy.AllOf, Guid.NewGuid(), "y", null).ShouldEmit);
    Assert.True(execution.RegisterJoinArrival(joinX, 2, EJoinPolicy.AllOf, Guid.NewGuid(), "x2", null).ShouldEmit);
  }

  [Fact]
  public void ExpectedBelowOne_IsTreatedAsOne()
  {
    var execution = NewExecution();
    var result = execution.RegisterJoinArrival(Guid.NewGuid(), 0, EJoinPolicy.AllOf, Guid.NewGuid(), "x", null);

    Assert.True(result.ShouldEmit);
  }
}
