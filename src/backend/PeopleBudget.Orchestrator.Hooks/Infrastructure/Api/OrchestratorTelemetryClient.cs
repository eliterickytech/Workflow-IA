using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using PeopleBudget.Orchestrator.Shared.Hooks;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Api;

/// <summary>
/// Telemetria de hooks (RIC-51/HOOKS-2) — POST na API do orquestrador usando o
/// CONTRATO COMPARTILHADO (PeopleBudget.Orchestrator.Shared): fonte unica do
/// shape entre server e client. Com execucao ativa -> /api/executions/{id}/
/// hook-events; sessao livre -> /api/hook-events. Falha SILENCIOSA (sem token,
/// API offline, timeout 2s) — telemetria nunca quebra um hook.
/// </summary>
/// <param name="state">Estado local — de onde saem o Bearer, a sessao e a execucao ativa.</param>
/// <param name="handler">
/// Transporte HTTP. Existe para teste: sem ele, provar o disjuntor exigiria uma API de verdade
/// fora do ar, e um teste que depende de porta fechada e um teste que falha por motivo errado.
/// </param>
public sealed class OrchestratorTelemetryClient(
  PeopleBudgetHomeState state,
  HttpMessageHandler? handler = null) : ITelemetrySink
{
  /// <summary>
  /// Cliente unico da instancia. Antes era um <c>HttpClient</c> por evento registrado, o que
  /// pagava abertura de conexao a cada hook.
  /// </summary>
  private readonly HttpClient _http = (handler is null ? new HttpClient() : new HttpClient(handler))
    .WithTimeout(TimeSpan.FromSeconds(2));

  /// <summary>
  /// Disjuntor: o primeiro envio que falha desliga a telemetria pelo resto do processo.
  ///
  /// <para>Sem isso, cada hook do evento esperava o timeout por conta propria. Com a API fora,
  /// um <c>PreToolUse</c> de shell pagava CINCO timeouts de 2s em sequencia — medido em 10,5s
  /// por tool call, com falha silenciosa: quem opera so sente a sessao arrastando, sem nenhuma
  /// mensagem que ligue a lentidao a API parada.</para>
  ///
  /// <para>Vale por INSTANCIA, e o composition root cria uma so por processo — entao o efeito
  /// e o mesmo de um estatico no uso real, sem o estado global que vazaria de um teste para o
  /// seguinte. Se a API nao respondeu ao primeiro hook, nao vai responder aos demais nos
  /// milissegundos seguintes: o custo maximo cai de cinco timeouts para um. Medido com a API
  /// parada: 10.488ms antes, 2.588ms depois.</para>
  /// </summary>
  private bool _offline;

  public void Record(string hookName, string status, string? output, string? error,
    DateTimeOffset startedAt, string? sessionId = null)
  {
    if (_offline) return;

    var token = state.LoadBearer();
    if (token is null) return;

    var request = new RecordHookEventGlobalRequest(
      HookName: hookName,
      Status: status,
      Output: Truncate(output, 2000),
      Error: Truncate(error, 2000),
      StartedAt: startedAt.UtcDateTime,
      CompletedAt: DateTimeOffset.UtcNow.UtcDateTime,
      SessionId: sessionId ?? state.SessionId);

    var json = JsonSerializer.Serialize(request, HooksJsonContext.Default.RecordHookEventGlobalRequest);

    var baseUrl = HookEnvironment.ApiBaseUrl();
    var url = state.ExecutionId is { } execId
      ? $"{baseUrl}/api/executions/{execId}/hook-events"
      : $"{baseUrl}/api/hook-events";

    try
    {
      using var post = new HttpRequestMessage(HttpMethod.Post, url)
      {
        Content = new StringContent(json, Encoding.UTF8, "application/json"),
      };
      post.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

      using var resp = _http.Send(post, HttpCompletionOption.ResponseHeadersRead);
      _ = resp.IsSuccessStatusCode;
    }
    catch (Exception)
    {
      _offline = true;
    }
  }

  private static string? Truncate(string? s, int max)
    => s is null ? null : (s.Length <= max ? s : s[..max]);
}

/// <summary>Contexto de serializacao source-gen (obrigatorio em Native AOT —
/// serializer por reflexao nao existe no binario nativo).</summary>
[JsonSourceGenerationOptions(
  PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
  DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(RecordHookEventGlobalRequest))]
internal partial class HooksJsonContext : JsonSerializerContext;

/// <summary>Ajusta o timeout devolvendo o proprio cliente, para uso em inicializador de campo.</summary>
internal static class HttpClientTimeoutExtensions
{
  /// <summary>Define o timeout e devolve o cliente.</summary>
  /// <param name="client">Cliente a configurar.</param>
  /// <param name="timeout">Tempo maximo de espera.</param>
  public static HttpClient WithTimeout(this HttpClient client, TimeSpan timeout)
  {
    client.Timeout = timeout;
    return client;
  }
}
