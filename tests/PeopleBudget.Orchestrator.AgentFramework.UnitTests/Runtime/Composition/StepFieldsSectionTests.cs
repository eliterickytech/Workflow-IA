using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Composition;

using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;

/// <summary>
/// Secao que instrui o agente a emitir os campos estruturados. Segue o padrao do
/// OUTPUT FORMAT: some quando nao ha o que declarar.
/// </summary>
public class StepFieldsSectionTests
{
  private static AgentAggregate AgentWith(params AgentFieldSpec[] fields)
  {
    var agent = AgentAggregate.Create("Architect", "d", Guid.NewGuid());
    if (fields.Length > 0)
      agent.ReplaceFields(fields, Guid.NewGuid());
    return agent;
  }

  [Fact]
  public void Build_WithoutContract_ReturnsEmpty()
    => Assert.Equal(string.Empty, PromptSections.BuildStepFieldsSection(AgentWith()));

  [Fact]
  public void Build_WithContract_DescribesFieldAndFencedBlock()
  {
    var agent = AgentWith(new AgentFieldSpec(
      "scope", EAgentFieldType.List, true, new[] { "backend", "frontend" }, "Areas afetadas."));

    var section = PromptSections.BuildStepFieldsSection(agent);

    Assert.Contains("=== STEP FIELDS ===", section);
    Assert.Contains("```step-fields", section);
    Assert.Contains("scope", section);
    Assert.Contains("lista de textos", section);
    Assert.Contains("obrigatorio", section);
    Assert.Contains("backend, frontend", section);
    Assert.Contains("Areas afetadas.", section);
  }

  [Fact]
  public void Build_TextField_IsDescribedAsSingleValue()
  {
    var agent = AgentWith(new AgentFieldSpec(
      "risk", EAgentFieldType.Text, false, Array.Empty<string>(), ""));

    var section = PromptSections.BuildStepFieldsSection(agent);

    Assert.Contains("texto unico", section);
    Assert.Contains("opcional", section);
  }

  /// <summary>Repetir a instrucao sem dizer o que falhou tende a reproduzir o
  /// mesmo erro, entao o reforco cita a violacao.</summary>
  [Fact]
  public void Build_WithReinforcement_LeadsWithWhatFailed()
  {
    var agent = AgentWith(new AgentFieldSpec(
      "scope", EAgentFieldType.List, true, Array.Empty<string>(), ""));

    var section = PromptSections.BuildStepFieldsSection(agent, "- Campo obrigatorio 'scope' ausente ou vazio.");

    Assert.Contains("ATENCAO", section);
    Assert.Contains("Campo obrigatorio 'scope' ausente", section);
  }

  [Fact]
  public void Build_WithoutReinforcement_HasNoWarningHeader()
  {
    var agent = AgentWith(new AgentFieldSpec(
      "scope", EAgentFieldType.List, true, Array.Empty<string>(), ""));

    Assert.DoesNotContain("ATENCAO", PromptSections.BuildStepFieldsSection(agent));
  }
}
