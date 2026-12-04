using PeopleBudget.Orchestrator.Hooks.Domain.Coverage;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Api;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Coverage;

/// <summary>Leitura da resposta de GET /api/devops/pull-requests e do registro de base.</summary>
public class OrchestratorPullRequestClientTests
{
  [Fact]
  public void StatusOk_ListaVerificada()
  {
    var query = OrchestratorPullRequestClient.Parse("""
      {"repository":"r","sourceBranch":"X","status":"ok","message":null,
       "pullRequests":[{"id":7,"status":"active","sourceBranch":"X","targetBranch":"master","url":null}]}
      """);

    Assert.True(query.Verified);
    Assert.Equal("master", Assert.Single(query.PullRequests).TargetBranch);
  }

  [Theory]
  [InlineData("""{"status":"no-credential","message":"Sem PAT","pullRequests":[]}""")]
  [InlineData("""{"status":"provider-error","message":"503","pullRequests":[]}""")]
  [InlineData("")]
  public void StatusDiferenteDeOk_NaoVerificado(string raw)
    => Assert.False(OrchestratorPullRequestClient.Parse(raw).Verified);

  [Fact]
  public void RegistroDeBase_LeEAcrescenta()
  {
    var text = BranchBaseRegistry.Append(null, "DRHOPERACAO-941", new BranchBase("hr-peoplebudget-ui", "master", "1a2b3c4"));
    text = BranchBaseRegistry.Append(text, "DRHOPERACAO-941", new BranchBase("hr-peoplebudget-management", "develop", null));

    var registry = BranchBaseRegistry.Parse(text);

    Assert.Equal("master", registry.Find("hr-peoplebudget-ui")!.Base);
    Assert.Equal("1a2b3c4", registry.Find("hr-peoplebudget-ui")!.Sha);
    Assert.Equal("develop", registry.Find("HR-PEOPLEBUDGET-MANAGEMENT")!.Base);
    Assert.Equal("master", BranchBaseRegistry.Parse("- repo: origin/master").Find("repo")!.Base);
  }
}
