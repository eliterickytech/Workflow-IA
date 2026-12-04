using System.Net;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Infrastructure.Integrations;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Integrations;

// Cobre o handshake de credenciais: validacoes por provider, montagem de request
// (jira cloud/server, linear, github, bitbucket, azure devops), e o mapeamento de
// status/erros. O HttpMessageHandler e falso (respostas canned / excecoes).
public class HttpConnectionTesterTests
{
  private static HttpConnectionTester Tester(HttpMessageHandler handler)
    => new(new HttpClient(handler), Substitute.For<ILogger<HttpConnectionTester>>());

  private static ConnectionTestInput Input(
    string provider, string? host = null, string? org = null, string pat = "pat-token-123", string kind = "tracker")
    => new(kind, provider, "user@totvs.com.br", host, org, null, pat);

  // ==== Validacoes de campos (sem rede) ====

  [Fact]
  public async Task TestAsync_Jira_WithoutHost_ReturnsFieldError()
  {
    var result = await Tester(new StubHandler((_, _) => Ok())).TestAsync(Input("jira"), CancellationToken.None);

    Assert.False(result.Ok);
    Assert.Contains("host", result.Message, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public async Task TestAsync_AzureDevops_WithoutOrganization_ReturnsFieldError()
  {
    var result = await Tester(new StubHandler((_, _) => Ok()))
      .TestAsync(Input("azuredevops"), CancellationToken.None);

    Assert.False(result.Ok);
    Assert.Contains("organizacao", result.Message, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public async Task TestAsync_WithoutPat_ReturnsFieldError()
  {
    var result = await Tester(new StubHandler((_, _) => Ok()))
      .TestAsync(Input("github", pat: "  "), CancellationToken.None);

    Assert.False(result.Ok);
    Assert.Contains("PAT", result.Message);
  }

  [Fact]
  public async Task TestAsync_UnknownProvider_ReturnsNotSupportedMessage()
  {
    var result = await Tester(new StubHandler((_, _) => Ok()))
      .TestAsync(Input("gitea"), CancellationToken.None);

    Assert.False(result.Ok);
    Assert.Contains("nao suportado", result.Message, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public async Task TestAsync_GitLab_UsaPrivateTokenNaInstanciaPadrao()
  {
    HttpRequestMessage? sent = null;
    var result = await Tester(new StubHandler((req, _) => { sent = req; return new HttpResponseMessage(HttpStatusCode.OK); }))
      .TestAsync(Input("gitlab", kind: "repository"), CancellationToken.None);

    Assert.True(result.Ok);
    Assert.Equal("https://gitlab.com/api/v4/user", sent!.RequestUri!.ToString());
    Assert.Equal("pat-token-123", sent.Headers.GetValues("PRIVATE-TOKEN").Single());
  }

  // ==== Status HTTP mapeados ====

  [Fact]
  public async Task TestAsync_Success_ReturnsOk()
  {
    var result = await Tester(new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK)))
      .TestAsync(Input("github"), CancellationToken.None);

    Assert.True(result.Ok);
    Assert.Contains("OK", result.Message);
  }

  [Theory]
  [InlineData(HttpStatusCode.Unauthorized, "401")]
  [InlineData(HttpStatusCode.Forbidden, "403")]
  public async Task TestAsync_UnauthorizedOrForbidden_ReportsInvalidCredentials(HttpStatusCode status, string code)
  {
    var result = await Tester(new StubHandler((_, _) => new HttpResponseMessage(status)))
      .TestAsync(Input("github"), CancellationToken.None);

    Assert.False(result.Ok);
    Assert.Contains("invalidas", result.Message, StringComparison.OrdinalIgnoreCase);
    Assert.Contains(code, result.Message);
  }

  [Fact]
  public async Task TestAsync_NotFound_ReportsResourceNotFound()
  {
    var result = await Tester(new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.NotFound)))
      .TestAsync(Input("github"), CancellationToken.None);

    Assert.False(result.Ok);
    Assert.Contains("nao encontrado", result.Message, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public async Task TestAsync_UnexpectedStatus_ReportsHttpStatus()
  {
    var result = await Tester(new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.InternalServerError)))
      .TestAsync(Input("github"), CancellationToken.None);

    Assert.False(result.Ok);
    Assert.Contains("500", result.Message);
  }

  // ==== Excecoes de rede ====

  [Fact]
  public async Task TestAsync_Timeout_ReportsTimeout()
  {
    var result = await Tester(new ThrowingHandler(new TaskCanceledException()))
      .TestAsync(Input("github"), CancellationToken.None);

    Assert.False(result.Ok);
    Assert.Contains("esgotado", result.Message, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public async Task TestAsync_NetworkError_ReportsNetworkFailure()
  {
    var result = await Tester(new ThrowingHandler(new HttpRequestException("boom")))
      .TestAsync(Input("github"), CancellationToken.None);

    Assert.False(result.Ok);
    Assert.Contains("rede", result.Message, StringComparison.OrdinalIgnoreCase);
  }

  // ==== Montagem de request por provider ====

  [Theory]
  [InlineData("jira", "https://acme.atlassian.net", null)]      // jira cloud
  [InlineData("jira", "https://jira.totvs.com.br", null)]       // jira server/DC
  [InlineData("linear", null, null)]
  [InlineData("bitbucket", null, null)]
  [InlineData("azuredevops", null, "my-org")]
  public async Task TestAsync_BuildsRequestPerProvider_AndSucceedsOn2xx(string provider, string? host, string? org)
  {
    var result = await Tester(new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK)))
      .TestAsync(Input(provider, host: host, org: org), CancellationToken.None);

    Assert.True(result.Ok);
  }

  [Fact]
  public async Task TestAsync_AzureDevops_RepositoryKind_Succeeds()
  {
    var result = await Tester(new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK)))
      .TestAsync(Input("azuredevops", org: "my-org", kind: "repository"), CancellationToken.None);

    Assert.True(result.Ok);
  }

  [Fact]
  public async Task TestAsync_Jira_FirstStrategyRejected_FallsBackToSecond()
  {
    // Server/DC (host nao-cloud) tenta [Server, Cloud]: 1a 401, 2a 200 -> OK.
    var handler = new StubHandler((_, i) =>
      new HttpResponseMessage(i == 0 ? HttpStatusCode.Unauthorized : HttpStatusCode.OK));

    var result = await Tester(handler).TestAsync(
      Input("jira", host: "https://jira.totvs.com.br"), CancellationToken.None);

    Assert.True(result.Ok);
  }

  private static HttpResponseMessage Ok() => new(HttpStatusCode.OK);

  // Handler que responde de acordo com (request, indice-da-chamada).
  private sealed class StubHandler : HttpMessageHandler
  {
    private readonly Func<HttpRequestMessage, int, HttpResponseMessage> _responder;
    private int _count;

    public StubHandler(Func<HttpRequestMessage, int, HttpResponseMessage> responder) => _responder = responder;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
      => Task.FromResult(_responder(request, _count++));
  }

  // Handler que sempre falha com a excecao dada (simula timeout/erro de rede).
  private sealed class ThrowingHandler : HttpMessageHandler
  {
    private readonly Exception _ex;

    public ThrowingHandler(Exception ex) => _ex = ex;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
      => Task.FromException<HttpResponseMessage>(_ex);
  }
}
