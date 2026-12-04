using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Parsing;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Parsing;

/// <summary>
/// O parser e tolerante por contrato: saida de LLM erra formato por natureza,
/// entao toda entrada ruim vira violacao reportada, nunca excecao.
/// </summary>
public class StepFieldsParserTests
{
  private static AgentFieldSpec Scope(bool required = true, params string[] allowed) => new(
    "scope",
    EAgentFieldType.List,
    required,
    allowed,
    "Areas afetadas pela issue.");

  private static IReadOnlyCollection<AgentFieldSpec> Contract(params AgentFieldSpec[] specs) => specs;

  private static string Block(string json) => $"Relatorio do agente.\n\n```step-fields\n{json}\n```\n\nFim.";

  [Fact]
  public void Parse_WithoutContract_ReturnsEmptyWithoutInspectingOutput()
  {
    var result = StepFieldsParser.Parse("qualquer coisa", Array.Empty<AgentFieldSpec>());

    Assert.Empty(result.Fields);
    Assert.False(result.HasViolations);
  }

  [Fact]
  public void Parse_BlockMissing_ReportsViolationWithoutThrowing()
  {
    var result = StepFieldsParser.Parse("so prosa, sem bloco", Contract(Scope()));

    Assert.Empty(result.Fields);
    Assert.Contains(result.Violations, v => v.Contains("ausente"));
  }

  /// <summary>Este e o defeito do McpToolCallParser que NAO pode se repetir:
  /// la o JsonDocument.Parse fica fora de try/catch e lanca.</summary>
  [Fact]
  public void Parse_MalformedJson_ReportsViolationWithoutThrowing()
  {
    var result = StepFieldsParser.Parse(Block("{ \"scope\": [ }"), Contract(Scope()));

    Assert.Empty(result.Fields);
    Assert.Contains(result.Violations, v => v.Contains("nao e JSON valido"));
  }

  [Fact]
  public void Parse_ScalarValue_NormalizesToSingleItemList()
  {
    var result = StepFieldsParser.Parse(
      Block("{ \"scope\": \"backend\" }"),
      Contract(new AgentFieldSpec("scope", EAgentFieldType.Text, true, Array.Empty<string>(), "")));

    Assert.Equal(new[] { "backend" }, result.Fields["scope"]);
    Assert.False(result.HasViolations);
  }

  [Fact]
  public void Parse_ArrayValue_KeepsAllItems()
  {
    var result = StepFieldsParser.Parse(
      Block("{ \"scope\": [\"backend\", \"frontend\"] }"), Contract(Scope()));

    Assert.Equal(new[] { "backend", "frontend" }, result.Fields["scope"]);
    Assert.False(result.HasViolations);
  }

  [Fact]
  public void Parse_NumberAndBoolean_BecomeStrings()
  {
    var result = StepFieldsParser.Parse(
      Block("{ \"count\": 3, \"blocked\": true }"),
      Contract(new AgentFieldSpec("count", EAgentFieldType.Text, false, Array.Empty<string>(), "")));

    Assert.Equal(new[] { "3" }, result.Fields["count"]);
    Assert.Equal(new[] { "true" }, result.Fields["blocked"]);
  }

  [Fact]
  public void Parse_RequiredFieldMissing_IsViolation()
  {
    var result = StepFieldsParser.Parse(Block("{ \"outro\": \"x\" }"), Contract(Scope()));

    Assert.Contains(result.Violations, v => v.Contains("obrigatorio") && v.Contains("scope"));
  }

  [Fact]
  public void Parse_OptionalFieldMissing_IsNotViolation()
  {
    var result = StepFieldsParser.Parse(Block("{ \"outro\": \"x\" }"), Contract(Scope(required: false)));

    Assert.False(result.HasViolations);
  }

  [Fact]
  public void Parse_ValueOutsideAllowedValues_IsViolation()
  {
    var result = StepFieldsParser.Parse(
      Block("{ \"scope\": [\"backend\", \"mobile\"] }"),
      Contract(Scope(true, "backend", "frontend")));

    Assert.Contains(result.Violations, v => v.Contains("mobile"));
    Assert.Equal(new[] { "backend", "mobile" }, result.Fields["scope"]);
  }

  [Fact]
  public void Parse_AllowedValues_AreCaseInsensitive()
  {
    var result = StepFieldsParser.Parse(
      Block("{ \"scope\": [\"BackEnd\"] }"), Contract(Scope(true, "backend", "frontend")));

    Assert.False(result.HasViolations);
  }

  [Fact]
  public void Parse_TextFieldWithMultipleValues_IsViolation()
  {
    var result = StepFieldsParser.Parse(
      Block("{ \"scope\": [\"backend\", \"frontend\"] }"),
      Contract(new AgentFieldSpec("scope", EAgentFieldType.Text, true, Array.Empty<string>(), "")));

    Assert.Contains(result.Violations, v => v.Contains("unico valor"));
  }

  /// <summary>Se o agente se corrige ao longo da resposta, a ultima emissao
  /// vale.</summary>
  [Fact]
  public void Parse_MultipleBlocks_LastOneWins()
  {
    var output = Block("{ \"scope\": [\"backend\"] }") + Block("{ \"scope\": [\"frontend\"] }");

    var result = StepFieldsParser.Parse(output, Contract(Scope()));

    Assert.Equal(new[] { "frontend" }, result.Fields["scope"]);
  }

  [Fact]
  public void Parse_EmptyBlock_ReportsViolation()
  {
    var result = StepFieldsParser.Parse(Block("   "), Contract(Scope()));

    Assert.Contains(result.Violations, v => v.Contains("vazio"));
  }

  [Fact]
  public void Parse_NonObjectRoot_ReportsViolation()
  {
    var result = StepFieldsParser.Parse(Block("[\"backend\"]"), Contract(Scope()));

    Assert.Contains(result.Violations, v => v.Contains("objeto JSON"));
  }

  [Fact]
  public void Parse_FieldNameLookup_IsCaseInsensitive()
  {
    var result = StepFieldsParser.Parse(Block("{ \"Scope\": [\"backend\"] }"), Contract(Scope()));

    Assert.False(result.HasViolations);
    Assert.Equal(new[] { "backend" }, result.Fields["scope"]);
  }
}
