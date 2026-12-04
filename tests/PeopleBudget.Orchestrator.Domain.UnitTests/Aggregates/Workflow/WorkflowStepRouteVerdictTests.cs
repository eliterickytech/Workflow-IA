using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Workflow;

/// <summary>
/// Rota de veredito: casa pelo veredito do step, ignorando campo. Rota de campo
/// continua casando por campo, ignorando o veredito (regressao).
/// </summary>
public class WorkflowStepRouteVerdictTests
{
  private static WorkflowStepRoute VerdictRoute(EStepVerdict verdict, int maxIterations = 0)
    => new(null, EWorkflowRouteOperator.Equals, null, WorkflowStepId.CreateNew(), Verdict: verdict, MaxIterations: maxIterations);

  private static WorkflowStepRoute FieldRoute()
    => new("scope", EWorkflowRouteOperator.Contains, "backend", WorkflowStepId.CreateNew());

  private static Dictionary<string, IReadOnlyList<string>> Scope(params string[] values)
    => new(StringComparer.OrdinalIgnoreCase) { ["scope"] = values };

  [Fact]
  public void VerdictRoute_MatchesWhenVerdictEquals()
  {
    var route = VerdictRoute(EStepVerdict.Adjust);

    Assert.True(route.Matches(null, EStepVerdict.Adjust));
    Assert.False(route.Matches(null, EStepVerdict.Delivered));
    Assert.False(route.Matches(null, EStepVerdict.None));
  }

  /// <summary>RIC-271: zero numa rota AJUSTAR era loop sem teto; agora vale o piso.</summary>
  [Fact]
  public void AdjustRoute_WithoutCeiling_UsesDefaultCeiling()
    => Assert.Equal(
      WorkflowStepRoute.DefaultAdjustMaxIterations,
      VerdictRoute(EStepVerdict.Adjust).EffectiveMaxIterations);

  [Fact]
  public void AdjustRoute_WithExplicitCeiling_KeepsIt()
    => Assert.Equal(7, VerdictRoute(EStepVerdict.Adjust, maxIterations: 7).EffectiveMaxIterations);

  /// <summary>O piso e so para o loop de qualidade: rota que segue adiante nao forma
  /// loop e nao ganha teto inventado.</summary>
  [Theory]
  [InlineData(EStepVerdict.Delivered)]
  [InlineData(EStepVerdict.Blocked)]
  public void NonAdjustVerdictRoute_WithoutCeiling_StaysWithoutCeiling(EStepVerdict verdict)
    => Assert.Equal(0, VerdictRoute(verdict).EffectiveMaxIterations);

  [Fact]
  public void FieldRoute_WithoutCeiling_StaysWithoutCeiling()
    => Assert.Equal(0, FieldRoute().EffectiveMaxIterations);

  [Fact]
  public void VerdictRoute_IsVerdictRouteAndNeedsNoValue()
  {
    var route = VerdictRoute(EStepVerdict.Blocked);

    Assert.True(route.IsVerdictRoute);
    Assert.False(route.RequiresValue);
  }

  /// <summary>Rota de campo ignora o veredito — casa so pelos campos.</summary>
  [Fact]
  public void FieldRoute_IgnoresVerdict()
  {
    var route = FieldRoute();

    Assert.True(route.Matches(Scope("backend"), EStepVerdict.Adjust));
    Assert.True(route.Matches(Scope("backend"), EStepVerdict.None));
    Assert.False(route.Matches(Scope("frontend"), EStepVerdict.Adjust));
  }

  [Fact]
  public void FieldRoute_IsNotVerdictRoute()
    => Assert.False(FieldRoute().IsVerdictRoute);

  [Fact]
  public void VerdictRoute_CarriesMaxIterations()
    => Assert.Equal(3, VerdictRoute(EStepVerdict.Adjust, maxIterations: 3).MaxIterations);

  [Fact]
  public void DefaultRoute_NeverMatchesEvenWithVerdict()
  {
    var route = new WorkflowStepRoute(null, EWorkflowRouteOperator.Equals, null, WorkflowStepId.CreateNew(), IsDefault: true);

    Assert.False(route.Matches(null, EStepVerdict.Adjust));
  }
}
