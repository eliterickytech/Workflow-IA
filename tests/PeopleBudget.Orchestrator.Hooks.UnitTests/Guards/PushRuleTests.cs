using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Guards;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Guards;

/// <summary>
/// Ultima linha de defesa do fluxo de PR. Ate a RIC-272 nao havia teste nenhum desta regra — e
/// foi assim que ela passou meses protegendo <c>dev</c>, nome que nenhuma branch usa, enquanto
/// a branch compartilhada real, <c>develop</c>, aceitava push direto.
/// </summary>
public class PushRuleTests
{
  [Theory]
  [InlineData("git push origin develop")]
  [InlineData("git push origin HEAD:develop")]
  [InlineData("git push origin main")]
  [InlineData("git push origin master")]
  [InlineData("git push origin dev")]
  public void PushDiretoParaBranchCompartilhada_Bloqueia(string command)
    => Assert.Equal(EHookAction.Block, PushRule.Evaluate(command).Action);

  [Theory]
  [InlineData("git push -u origin RIC-272")]
  [InlineData("git push origin developer-tools")]
  [InlineData("git push origin feature/develop-x")]
  public void PushParaBranchDaIssue_Libera(string command)
    => Assert.Equal(EHookAction.Allow, PushRule.Evaluate(command).Action);

  [Fact]
  public void ForceEmBranchCompartilhada_BloqueiaComMensagemDeForce()
  {
    var decision = PushRule.Evaluate("git push --force origin develop");

    Assert.Equal(EHookAction.Block, decision.Action);
    Assert.Contains("--force", decision.Message);
  }

  [Fact]
  public void ForceEmBranchDaIssue_Libera()
    => Assert.Equal(
      EHookAction.Allow,
      PushRule.Evaluate("git push --force-with-lease origin RIC-271").Action);
}
