using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates;

/// <summary>
/// Contrato de CAMPOS estruturados, distinto do contrato de ARQUIVOS que
/// <c>Outputs</c> declara. Mesma politica de substituicao total.
///
/// Namespace na raiz (<c>...Aggregates</c>) de proposito: um namespace terminado
/// em <c>.Agent</c> sombrearia o tipo <c>Agent</c> nos demais testes da pasta.
/// </summary>
public class AgentFieldContractTests
{
  private static Agent NewAgent() => Agent.Create("Architect", "d", Guid.NewGuid());

  private static AgentFieldSpec Field(
    string name,
    EAgentFieldType type = EAgentFieldType.List,
    bool required = true,
    params string[] allowed)
    => new(name, type, required, allowed, "desc");

  [Fact]
  public void NewAgent_HasNoFieldContract()
    => Assert.Empty(NewAgent().Fields);

  [Fact]
  public void ReplaceFields_StoresContractAndIncrementsVersion()
  {
    var agent = NewAgent();
    var before = agent.Version;

    agent.ReplaceFields(new[] { Field("scope", allowed: new[] { "backend", "frontend" }) }, Guid.NewGuid());

    var field = Assert.Single(agent.Fields);
    Assert.Equal("scope", field.Name);
    Assert.Equal(EAgentFieldType.List, field.Type);
    Assert.True(field.Required);
    Assert.Equal(new[] { "backend", "frontend" }, field.AllowedValues);
    Assert.NotEqual(before, agent.Version);
  }

  [Fact]
  public void ReplaceFields_IsTotalReplacement()
  {
    var agent = NewAgent();
    agent.ReplaceFields(new[] { Field("scope"), Field("risk") }, Guid.NewGuid());

    agent.ReplaceFields(new[] { Field("risk") }, Guid.NewGuid());

    Assert.Equal(new[] { "risk" }, agent.Fields.Select(f => f.Name));
  }

  [Fact]
  public void ReplaceFields_TrimsNameAndDropsBlank()
  {
    var agent = NewAgent();

    agent.ReplaceFields(new[] { Field("  scope  "), Field("   ") }, Guid.NewGuid());

    var field = Assert.Single(agent.Fields);
    Assert.Equal("scope", field.Name);
  }

  /// <summary>A rota consulta o campo pelo nome, entao dois campos com o mesmo
  /// nome em caixas diferentes seriam ambiguos.</summary>
  [Fact]
  public void ReplaceFields_DeduplicatesByNameIgnoringCase()
  {
    var agent = NewAgent();

    agent.ReplaceFields(
      new[] { Field("scope", allowed: new[] { "backend" }), Field("SCOPE", allowed: new[] { "frontend" }) },
      Guid.NewGuid());

    var field = Assert.Single(agent.Fields);
    Assert.Equal(new[] { "frontend" }, field.AllowedValues);
  }

  [Fact]
  public void ReplaceFields_CleansAllowedValues()
  {
    var agent = NewAgent();

    agent.ReplaceFields(
      new[] { Field("scope", allowed: new[] { " backend ", "backend", "", "frontend" }) },
      Guid.NewGuid());

    Assert.Equal(new[] { "backend", "frontend" }, Assert.Single(agent.Fields).AllowedValues);
  }

  [Fact]
  public void ReplaceFields_WithNull_ClearsContract()
  {
    var agent = NewAgent();
    agent.ReplaceFields(new[] { Field("scope") }, Guid.NewGuid());

    agent.ReplaceFields(null!, Guid.NewGuid());

    Assert.Empty(agent.Fields);
  }

  /// <summary>Outputs declara arquivos, Fields declara campos. Mexer num nao
  /// pode afetar o outro.</summary>
  [Fact]
  public void ReplaceFields_DoesNotAffectOutputs()
  {
    var agent = NewAgent();
    agent.ReplaceOutputs(new[] { new AgentOutput("spec.md", "documentation", true, "d") }, Guid.NewGuid());

    agent.ReplaceFields(new[] { Field("scope") }, Guid.NewGuid());

    Assert.Single(agent.Outputs);
    Assert.Single(agent.Fields);
  }
}
