using System.Net;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Infrastructure.Integrations;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Integrations;

/// <summary>Consulta de PR por branch no Azure Repos, com HttpMessageHandler falso.</summary>
public class AzureDevOpsPullRequestLookupTests
{
  private static readonly PullRequestLookupRequest Request =
    new("https://dev.azure.com/totvstfs", "HR-PeopleBudget", "hr-peoplebudget-management", "DRHOPERACAO-941", "pat");

  [Fact]
  public async Task LeOsPrsDaBranchComDestinoSemRefsHeads()
  {
    HttpRequestMessage? sent = null;
    var lookup = new AzureDevOpsPullRequestLookup(new HttpClient(new Stub(request =>
    {
      sent = request;
      return new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent("""
          {"value":[{"pullRequestId":7,"status":"active","sourceRefName":"refs/heads/DRHOPERACAO-941",
            "targetRefName":"refs/heads/master","repository":{"webUrl":"https://dev.azure.com/totvstfs/HR/_git/repo"}}]}
          """),
      };
    })));

    var result = await lookup.FindBySourceBranchAsync(Request);

    Assert.Null(result.Error);
    var pr = Assert.Single(result.PullRequests);
    Assert.Equal(7, pr.Id);
    Assert.Equal("master", pr.TargetBranch);
    Assert.Equal("DRHOPERACAO-941", pr.SourceBranch);
    Assert.StartsWith("https://dev.azure.com/totvstfs/HR-PeopleBudget/_apis/git/repositories/hr-peoplebudget-management/pullrequests",
      sent!.RequestUri!.ToString());
    Assert.Contains("searchCriteria.status=all", sent.RequestUri.ToString());
    Assert.Equal("Basic", sent.Headers.Authorization!.Scheme);
  }

  [Fact]
  public async Task StatusDeErro_ViraErroENaoExcecao()
  {
    var lookup = new AzureDevOpsPullRequestLookup(new HttpClient(new Stub(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized))));

    var result = await lookup.FindBySourceBranchAsync(Request);

    Assert.Contains("401", result.Error);
    Assert.Empty(result.PullRequests);
  }

  [Fact]
  public async Task FalhaDeRede_ViraErro()
  {
    var lookup = new AzureDevOpsPullRequestLookup(new HttpClient(new Stub(_ => throw new HttpRequestException("sem rede"))));

    var result = await lookup.FindBySourceBranchAsync(Request);

    Assert.Contains("indisponivel", result.Error);
  }

  private sealed class Stub(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
      => Task.FromResult(responder(request));
  }
}
