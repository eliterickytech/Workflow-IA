using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

/// <summary>
/// A branch de trabalho tem o nome da ISSUE e parte da base do tipo da ISSUE: a branch de
/// desenvolvimento (padrao <c>dev</c>) para Story e demais tipos, <c>master</c> para manutencao.
/// A regra recebe a base e a usa na comparacao e nas mensagens.
/// </summary>
public class BranchValidationRuleTests
{
  private const string Issue = "DRHOPERACAO-900";
  private const string BaseSha = "aaaaaaaa11111111";

  private static GitOutcome Ok(string output) => new(true, output, string.Empty);

  private static GitOutcome Failed(string error) => new(false, string.Empty, error);

  private static RepoGitState State(
    string head = Issue, GitOutcome? baseRef = null, string mergeBase = BaseSha, string status = "")
    => new("management", "c:/repos/management", PathExists: true, IsGitRepo: true,
      Ok(head), baseRef ?? Ok(BaseSha), Ok(mergeBase), Ok(status));

  [Fact]
  public void BasePadrao_EDev()
  {
    var finding = BranchValidationRule.Evaluate(State(), Issue);

    Assert.Equal("ok", finding.Status);
    Assert.Contains("origin/dev", finding.Message);
  }

  [Fact]
  public void Manutencao_PartindoDeMaster_Passa_ECitaMasterNaMensagem()
  {
    var finding = BranchValidationRule.Evaluate(State(), Issue, "master");

    Assert.Equal("ok", finding.Status);
    Assert.Contains("origin/master", finding.Message);
    Assert.DoesNotContain("origin/dev", finding.Message);
  }

  [Fact]
  public void BaseNaoResolvida_Reprova_ComONomeDaBase()
  {
    var finding = BranchValidationRule.Evaluate(State(baseRef: Failed("unknown revision")), Issue, "master");

    Assert.Equal("fail", finding.Status);
    Assert.Contains("origin/master", finding.Message);
  }

  [Fact]
  public void MergeBaseDiferenteDaBase_Alerta_ComONomeDaBase()
  {
    var finding = BranchValidationRule.Evaluate(State(mergeBase: "bbbbbbbb22222222"), Issue, "master");

    Assert.Equal("warn", finding.Status);
    Assert.Contains("divergiu de master", finding.Message);
  }

  [Fact]
  public void NomeDiferenteDaIssue_Reprova()
  {
    var finding = BranchValidationRule.Evaluate(State(head: "feature/" + Issue), Issue, "master");

    Assert.Equal("fail", finding.Status);
    Assert.Contains($"esperado '{Issue}'", finding.Message);
  }
}
