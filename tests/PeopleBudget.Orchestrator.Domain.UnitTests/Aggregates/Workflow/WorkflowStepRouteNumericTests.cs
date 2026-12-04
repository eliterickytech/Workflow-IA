using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Workflow;

/// <summary>
/// RIC-227 (Frente 3): o corte que decide um atalho no fluxo — "o refinamento publicado
/// cobre 90% do entendimento?" — vive no CADASTRO do workflow, como condicao de rota, e nao
/// no texto de um prompt. Para isso a rota precisa comparar numero, nao so conjunto.
/// </summary>
public class WorkflowStepRouteNumericTests
{
  private static WorkflowStepRoute Route(EWorkflowRouteOperator op, string? value) =>
    new("aderencia", op, value, new WorkflowStepId(Guid.NewGuid()));

  private static Dictionary<string, IReadOnlyList<string>> Emitted(params string[] values) =>
    new(StringComparer.OrdinalIgnoreCase) { ["aderencia"] = values };

  [Theory]
  [InlineData("92", true)]
  [InlineData("90", true)]
  [InlineData("89.9", false)]
  [InlineData("0", false)]
  public void GreaterThanOrEqual_ComparesAsNumberNotText(string emitted, bool esperado)
    => Assert.Equal(
      esperado,
      Route(EWorkflowRouteOperator.GreaterThanOrEqual, "90").Matches(Emitted(emitted)));

  /// <summary>O par do atalho: abaixo do corte, o fluxo segue pelo caminho completo.</summary>
  [Theory]
  [InlineData("89", true)]
  [InlineData("90", false)]
  public void LessThan_ClosesTheShortcutPair(string emitted, bool esperado)
    => Assert.Equal(
      esperado,
      Route(EWorkflowRouteOperator.LessThan, "90").Matches(Emitted(emitted)));

  /// <summary>Comparacao textual diria que "9" > "90"; a numerica nao.</summary>
  [Fact]
  public void GreaterThanOrEqual_DoesNotFallForLexicographicComparison()
    => Assert.False(Route(EWorkflowRouteOperator.GreaterThanOrEqual, "90").Matches(Emitted("9")));

  /// <summary>Agente que responde texto onde a rota espera numero NAO pode disparar um
  /// atalho por acidente.</summary>
  [Theory]
  [InlineData("alta")]
  [InlineData("")]
  [InlineData("  ")]
  public void GreaterThanOrEqual_WithNonNumericValue_DoesNotMatch(string emitted)
    => Assert.False(Route(EWorkflowRouteOperator.GreaterThanOrEqual, "90").Matches(Emitted(emitted)));

  [Fact]
  public void GreaterThanOrEqual_WithMissingField_DoesNotMatch()
    => Assert.False(Route(EWorkflowRouteOperator.GreaterThanOrEqual, "90").Matches(null));

  /// <summary>Rota mal cadastrada (sem valor de comparacao) nao casa, em vez de casar
  /// sempre.</summary>
  [Fact]
  public void NumericOperator_WithoutThreshold_DoesNotMatch()
    => Assert.False(Route(EWorkflowRouteOperator.GreaterThanOrEqual, null).Matches(Emitted("99")));

  /// <summary>O agente pode escrever "92%" ou "92.5" — o ponto decimal nao pode depender da
  /// cultura da maquina que roda o worker.</summary>
  [Theory]
  [InlineData("92%")]
  [InlineData("92.5")]
  public void NumericOperator_AcceptsPercentSignAndInvariantDecimal(string emitted)
    => Assert.True(Route(EWorkflowRouteOperator.GreaterThanOrEqual, "90").Matches(Emitted(emitted)));

  [Fact]
  public void LessThanOrEqual_AndGreaterThan_Work()
  {
    Assert.True(Route(EWorkflowRouteOperator.LessThanOrEqual, "90").Matches(Emitted("90")));
    Assert.False(Route(EWorkflowRouteOperator.GreaterThan, "90").Matches(Emitted("90")));
    Assert.True(Route(EWorkflowRouteOperator.GreaterThan, "90").Matches(Emitted("91")));
  }
}
