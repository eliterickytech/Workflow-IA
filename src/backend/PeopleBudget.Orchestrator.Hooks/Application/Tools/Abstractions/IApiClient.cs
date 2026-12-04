using System.Text.Json.Nodes;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

/// <summary>Resposta crua de uma chamada HTTP a API do orquestrador.</summary>
public sealed record ApiResponse(int Status, string? Body, string? Error = null)
{
  public bool Ok => Status is >= 200 and < 300;

  /// <summary>Corpo parseado como objeto JSON, ou null se nao for objeto.</summary>
  public JsonObject? Json()
  {
    try { return Body is null ? null : JsonNode.Parse(Body) as JsonObject; }
    catch (Exception) { return null; }
  }

  /// <summary>Corpo parseado como node JSON (objeto, array ou escalar).</summary>
  public JsonNode? Node()
  {
    try { return Body is null ? null : JsonNode.Parse(Body); }
    catch (Exception) { return null; }
  }
}

/// <summary>
/// Cliente HTTP unico das tools de tracking (substitui os <c>api_call</c>
/// duplicados nos .py). Resolve base URL e Bearer do nucleo comum; em 401
/// re-autentica com credenciais de ambiente e repete uma vez (DT-09) — retry que
/// os .py nao tinham. Nunca lanca: falha de rede vira <see cref="ApiResponse"/>
/// com <c>Status = 0</c> e <c>Error</c> preenchido.
/// </summary>
public interface IApiClient
{
  ApiResponse Send(string method, string path, JsonNode? body = null, bool auth = true, int timeoutSeconds = 30);
}
