using System.Net;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Tools;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

/// <summary>
/// Comportamento do cliente apos a RIC-136: o Bearer vem da sessao do usuario logado e o
/// 401 NAO tenta mais re-login — a senha saiu do ambiente, entao renovar exige o Portal.
/// O que se cobra aqui e que essa perda de conveniencia seja dita, e nao silenciosa.
/// </summary>
public class HttpApiClientTests
{
  private static TrackingConfig Config() => new(
    Environment: "local",
    Endpoints: new Dictionary<string, string> { ["local"] = "http://localhost:6678" },
    Api: new ApiSettings("/api/executions", "/health", null, 60, true));

  private static IUserSessionReader Sessions(string? token, string diagnostic = "sessao de teste")
  {
    var sessions = Substitute.For<IUserSessionReader>();
    sessions.GetValidToken().Returns(token);
    sessions.Resolve().Returns(new UserSessionResolution(null, diagnostic));
    return sessions;
  }

  [Fact]
  public void Sends_bearer_from_user_session()
  {
    var handler = new StubHandler(Reply(HttpStatusCode.OK, "{\"id\":\"exec-1\"}"));

    var resp = new HttpApiClient(Config(), Sessions("token-do-usuario"), () => handler)
      .Send("GET", "/api/executions/exec-1");

    Assert.True(resp.Ok);
    Assert.Equal("token-do-usuario", handler.AuthHeaders[0]);
  }

  [Fact]
  public void Does_not_retry_on_401_and_explains_how_to_recover()
  {
    var handler = new StubHandler(Reply(HttpStatusCode.Unauthorized, "{}"));

    var resp = new HttpApiClient(Config(), Sessions("token-vencido", "sessao expirou"), () => handler)
      .Send("GET", "/api/executions/exec-1");

    Assert.Equal(401, resp.Status);
    Assert.Single(handler.AuthHeaders);
    Assert.Contains("login no Portal", resp.Error);
    Assert.Contains("sessao expirou", resp.Error);
  }

  [Fact]
  public void Without_session_sends_no_authorization_header()
  {
    var handler = new StubHandler(Reply(HttpStatusCode.Unauthorized, "{}"));

    new HttpApiClient(Config(), Sessions(null), () => handler)
      .Send("GET", "/api/executions/exec-1");

    Assert.Null(handler.AuthHeaders[0]);
  }

  [Fact]
  public void Network_failure_returns_status_zero_not_throw()
  {
    var resp = new HttpApiClient(Config(), Sessions(null), () => new ThrowingHandler())
      .Send("GET", "/api/executions/exec-1", auth: false);

    Assert.Equal(0, resp.Status);
    Assert.False(resp.Ok);
    Assert.NotNull(resp.Error);
  }

  private static HttpResponseMessage Reply(HttpStatusCode code, string body)
    => new(code) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };

  private sealed class StubHandler(params HttpResponseMessage[] responses) : HttpMessageHandler
  {
    private readonly Queue<HttpResponseMessage> _responses = new(responses);
    public List<string?> AuthHeaders { get; } = new();

    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
      AuthHeaders.Add(request.Headers.Authorization?.Parameter);
      return _responses.Dequeue();
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
      => Task.FromResult(Send(request, cancellationToken));
  }

  private sealed class ThrowingHandler : HttpMessageHandler
  {
    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
      => throw new HttpRequestException("connection refused");

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
      => throw new HttpRequestException("connection refused");
  }
}
