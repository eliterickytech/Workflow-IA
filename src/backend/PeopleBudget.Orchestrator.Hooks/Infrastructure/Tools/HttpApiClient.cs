using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Tools;

/// <summary>
/// Cliente HTTP unico das tools de tracking. Resolve base URL (endpoints[env]) e Bearer da
/// sessao do usuario logado (<see cref="IUserSessionReader"/>). Nunca lanca: falha de rede
/// vira <see cref="ApiResponse"/> com <c>Status = 0</c> e <c>Error</c>.
///
/// Ate a RIC-136 um 401 disparava re-login automatico com usuario e senha de variavel de
/// ambiente. Isso saiu junto com a senha: sem credencial guardada nao ha como renovar, entao
/// 401 passa a significar "faca login no Portal" — dito explicitamente, para nao virar um
/// erro opaco no meio de um workflow.
/// </summary>
public sealed class HttpApiClient(
  TrackingConfig config,
  IUserSessionReader sessions,
  Func<HttpMessageHandler>? handlerFactory = null)
  : IApiClient
{
  /// <summary>Texto anexado ao 401 — a acao corretiva mudou e precisa ser dita.</summary>
  public const string ExpiredSessionHint =
    "Sessao invalida ou expirada. Faca login no Portal para renovar; o hook nao autentica "
    + "por conta propria desde a RIC-136.";

  private HttpClient NewClient(int timeoutSeconds)
    => handlerFactory is null
      ? new HttpClient { Timeout = TimeSpan.FromSeconds(timeoutSeconds) }
      : new HttpClient(handlerFactory(), disposeHandler: false) { Timeout = TimeSpan.FromSeconds(timeoutSeconds) };

  public ApiResponse Send(string method, string path, JsonNode? body = null, bool auth = true, int timeoutSeconds = 30)
  {
    var bearer = auth ? sessions.GetValidToken() : null;
    var response = Execute(method, path, body, bearer, timeoutSeconds);

    if (auth && response.Status == 401)
      return response with { Error = $"{ExpiredSessionHint} ({sessions.Resolve().Diagnostic})" };

    return response;
  }

  private ApiResponse Execute(string method, string path, JsonNode? body, string? bearer, int timeoutSeconds)
  {
    var url = $"{config.BaseUrl}{path}";
    try
    {
      using var http = NewClient(timeoutSeconds);
      if (bearer is not null)
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearer);

      using var request = new HttpRequestMessage(new HttpMethod(method), url);
      if (body is not null)
        request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");

      using var resp = http.Send(request);
      var raw = new StreamReader(resp.Content.ReadAsStream()).ReadToEnd();
      return new ApiResponse((int)resp.StatusCode, raw);
    }
    catch (Exception ex)
    {
      return new ApiResponse(0, null, ex.Message);
    }
  }
}
