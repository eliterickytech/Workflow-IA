using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Workflow;

/// <summary>
/// Todo valor de campo e lista, inclusive quando o contrato declara valor unico.
/// Por isso Contains e Equals nao sao sinonimos: contencao pergunta se o valor
/// esta entre os emitidos, igualdade pergunta se ele e o UNICO emitido.
/// </summary>
public class WorkflowStepRouteTests
{
  private static WorkflowStepRoute Route(
    EWorkflowRouteOperator op, string? value = "backend", string? field = "scope")
    => new(field, op, value, WorkflowStepId.CreateNew());

  private static Dictionary<string, IReadOnlyList<string>> Fields(params string[] values)
    => new(StringComparer.OrdinalIgnoreCase) { ["scope"] = values };

  [Fact]
  public void Contains_MatchesWhenListHasTheValue()
  {
    Assert.True(Route(EWorkflowRouteOperator.Contains).Matches(Fields("backend", "frontend")));
    Assert.False(Route(EWorkflowRouteOperator.Contains).Matches(Fields("frontend")));
  }

  /// <summary>O caso que justifica ter Equals separado de Contains: expressar
  /// "o escopo e SO backend".</summary>
  [Fact]
  public void Equals_MatchesOnlyWhenListIsExactlyTheValue()
  {
    Assert.True(Route(EWorkflowRouteOperator.Equals).Matches(Fields("backend")));
    Assert.False(Route(EWorkflowRouteOperator.Equals).Matches(Fields("backend", "frontend")));
  }

  [Fact]
  public void NotContains_AndNotEquals_AreTheNegations()
  {
    Assert.True(Route(EWorkflowRouteOperator.NotContains).Matches(Fields("frontend")));
    Assert.False(Route(EWorkflowRouteOperator.NotContains).Matches(Fields("backend")));
    Assert.True(Route(EWorkflowRouteOperator.NotEquals).Matches(Fields("backend", "frontend")));
    Assert.False(Route(EWorkflowRouteOperator.NotEquals).Matches(Fields("backend")));
  }

  [Fact]
  public void Exists_LooksAtPresenceNotValue()
  {
    var route = Route(EWorkflowRouteOperator.Exists, value: null);

    Assert.True(route.Matches(Fields("qualquer")));
    Assert.False(route.Matches(Fields()));
    Assert.False(route.Matches(new Dictionary<string, IReadOnlyList<string>>()));
  }

  [Fact]
  public void NotExists_MatchesAbsentOrEmptyField()
  {
    var route = Route(EWorkflowRouteOperator.NotExists, value: null);

    Assert.True(route.Matches(new Dictionary<string, IReadOnlyList<string>>()));
    Assert.True(route.Matches(Fields()));
    Assert.False(route.Matches(Fields("backend")));
  }

  [Fact]
  public void Comparison_IgnoresCase()
  {
    Assert.True(Route(EWorkflowRouteOperator.Contains, "BackEnd").Matches(Fields("backend")));
    Assert.True(Route(EWorkflowRouteOperator.Equals, "BACKEND").Matches(Fields("backend")));
  }

  [Fact]
  public void FieldLookup_IgnoresCase()
  {
    var fields = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
    {
      ["Scope"] = new[] { "backend" }
    };

    Assert.True(Route(EWorkflowRouteOperator.Contains).Matches(fields));
  }

  [Fact]
  public void NullFields_NeverMatchPositiveOperators()
  {
    Assert.False(Route(EWorkflowRouteOperator.Contains).Matches(null));
    Assert.False(Route(EWorkflowRouteOperator.Equals).Matches(null));
    Assert.False(Route(EWorkflowRouteOperator.Exists, value: null).Matches(null));
    Assert.True(Route(EWorkflowRouteOperator.NotExists, value: null).Matches(null));
  }

  /// <summary>A rota default nunca "casa" sozinha: quem a aciona e o compilador
  /// do grafo, quando nenhuma nao-default casou.</summary>
  [Fact]
  public void DefaultRoute_NeverMatchesOnItsOwn()
  {
    var route = new WorkflowStepRoute(null, EWorkflowRouteOperator.Equals, null, WorkflowStepId.CreateNew(), IsDefault: true);

    Assert.False(route.Matches(Fields("backend")));
    Assert.False(route.Matches(null));
  }

  [Fact]
  public void RouteWithoutField_DoesNotMatch()
    => Assert.False(Route(EWorkflowRouteOperator.Contains, field: null).Matches(Fields("backend")));

  [Theory]
  [InlineData(EWorkflowRouteOperator.Equals, true)]
  [InlineData(EWorkflowRouteOperator.NotEquals, true)]
  [InlineData(EWorkflowRouteOperator.Contains, true)]
  [InlineData(EWorkflowRouteOperator.NotContains, true)]
  [InlineData(EWorkflowRouteOperator.Exists, false)]
  [InlineData(EWorkflowRouteOperator.NotExists, false)]
  public void RequiresValue_IsFalseOnlyForPresenceOperators(EWorkflowRouteOperator op, bool expected)
    => Assert.Equal(expected, Route(op).RequiresValue);
}
