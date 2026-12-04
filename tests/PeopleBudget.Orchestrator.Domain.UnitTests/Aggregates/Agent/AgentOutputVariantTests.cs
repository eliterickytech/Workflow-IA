using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates;

/// <summary>
/// Filtro de outputs por variante de workflow (RIC-101). O ponto sensivel: um output declarado so
/// no sdd_simple (ex.: spec.md) NAO pode ser exigido no basic — era o defeito da uniao da M119.
/// </summary>
public class AgentOutputVariantTests
{
  private static AgentAggregate WithOutputs(params AgentOutput[] outputs)
  {
    var agent = AgentAggregate.Create("ProductOwner", "desc", Guid.NewGuid());
    agent.ReplaceOutputs(outputs, Guid.NewGuid());
    return agent;
  }

  [Fact]
  public void OutputSemVariantes_ValeParaQualquerVariante()
  {
    var output = new AgentOutput("progress.md", "documentation", true, "d");

    Assert.True(output.AppliesTo("basic"));
    Assert.True(output.AppliesTo("sdd_simple"));
    Assert.True(output.AppliesTo(null));
    Assert.Empty(output.WorkflowVariants);
  }

  [Fact]
  public void OutputComVariante_SoValeNaVarianteDeclarada()
  {
    var specSddOnly = new AgentOutput("spec.md", "documentation", true, "d", new[] { "sdd_simple" });

    Assert.True(specSddOnly.AppliesTo("sdd_simple"));
    Assert.False(specSddOnly.AppliesTo("basic"));
    Assert.False(specSddOnly.AppliesTo("middle"));
  }

  [Fact]
  public void VarianteNulaOuVazia_NaoFiltra()
  {
    var specSddOnly = new AgentOutput("spec.md", "documentation", true, "d", new[] { "sdd_simple" });

    Assert.True(specSddOnly.AppliesTo(null));
    Assert.True(specSddOnly.AppliesTo(""));
  }

  [Fact]
  public void OutputsForVariant_Basic_NaoTrazSpecDoSddSimple()
  {
    var agent = WithOutputs(
      new AgentOutput("progress.md", "documentation", true, "sempre"),
      new AgentOutput("spec.md", "documentation", true, "so sdd", new[] { "sdd_simple" }),
      new AgentOutput("00-business-context.md", "documentation", true, "basic+middle", new[] { "basic", "middle" }));

    var basic = agent.OutputsForVariant("basic").Select(o => o.Name).ToList();

    Assert.Contains("progress.md", basic);
    Assert.Contains("00-business-context.md", basic);
    Assert.DoesNotContain("spec.md", basic);
  }

  [Fact]
  public void OutputsForVariant_SddSimple_TrazSpec()
  {
    var agent = WithOutputs(
      new AgentOutput("progress.md", "documentation", true, "sempre"),
      new AgentOutput("spec.md", "documentation", true, "so sdd", new[] { "sdd_simple" }));

    var sdd = agent.OutputsForVariant("sdd_simple").Select(o => o.Name).ToList();

    Assert.Contains("progress.md", sdd);
    Assert.Contains("spec.md", sdd);
  }

  [Fact]
  public void OutputsForVariant_VarianteNula_TrazTudo()
  {
    var agent = WithOutputs(
      new AgentOutput("progress.md", "documentation", true, "sempre"),
      new AgentOutput("spec.md", "documentation", true, "so sdd", new[] { "sdd_simple" }));

    Assert.Equal(2, agent.OutputsForVariant(null).Count);
  }

  [Fact]
  public void WorkflowVariants_NuncaNull_MesmoConstruindoComNull()
    => Assert.NotNull(new AgentOutput("x", "y", false, "z", null).WorkflowVariants);
}
