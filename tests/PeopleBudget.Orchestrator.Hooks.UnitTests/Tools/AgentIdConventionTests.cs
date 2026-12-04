using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

/// <summary>
/// Resolucao do agent-id do workflow para o nome canonico do catalogo (RIC-101). Sem isso o
/// lookup por nome falhava (o workflow passa <c>product_owner_basic</c>, o catalogo guarda
/// <c>ProductOwner</c>) e o step_completion caia no config.
/// </summary>
public class AgentIdConventionTests
{
  [Theory]
  [InlineData("product_owner_basic", "ProductOwner")]
  [InlineData("product_owner_middle", "ProductOwner")]
  [InlineData("product_owner_sdd_simple", "ProductOwner")]
  [InlineData("product_owner_final_basic", "ProductOwnerFinal")]
  [InlineData("requirements_analyst_sdd_simple", "RequirementsAnalyst")]
  [InlineData("roundtable_facilitator_sdd_simple", "RoundtableFacilitator")]
  public void RemoveSufixoDeVariante_EConverteParaPascal(string agentId, string expected)
    => Assert.Equal(expected, AgentIdConvention.CanonicalName(agentId));

  [Theory]
  [InlineData("code_reviewer", "CodeReviewer")]
  [InlineData("test_automation", "TestAutomation")]
  [InlineData("roundtable_facilitator", "RoundtableFacilitator")]
  public void IdSemVariante_SoConverteParaPascal(string agentId, string expected)
    => Assert.Equal(expected, AgentIdConvention.CanonicalName(agentId));

  [Fact]
  public void NaoConfundeMiddleComParteDoNome()
    => Assert.Equal("ProductOwner", AgentIdConvention.CanonicalName("product_owner_middle"));

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void VazioRetornaVazio(string agentId)
    => Assert.Equal(string.Empty, AgentIdConvention.CanonicalName(agentId));
}
