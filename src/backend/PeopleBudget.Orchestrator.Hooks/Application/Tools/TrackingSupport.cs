using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>
/// Apoio comum as tools de tracking: preflight de autenticacao (paridade com o
/// "token ausente -> exit 2" dos .py, mas ciente do retry 401 do
/// <see cref="IApiClient"/>) e helpers de leitura/impressao de JSON.
/// </summary>
internal static class TrackingSupport
{
  public const string NoTokenMessage =
    "[ERRO] Sem sessao valida. Faca login no Portal e rode 'ma-hooks auth_status' para conferir.";

  /// <summary>
  /// Ha sessao do usuario logado com token dentro da validade. Desde a RIC-136 nao existe
  /// mais o caminho alternativo de credenciais de ambiente: sem sessao, a tool para e diz
  /// o que fazer, em vez de autenticar como um admin compartilhado.
  /// </summary>
  public static bool HasUsableSession(IUserSessionReader sessions)
    => sessions.GetValidToken() is not null;

  public static string PrettyJson(ApiResponse resp)
    => resp.Node()?.ToJsonString(new JsonSerializerOptions { WriteIndented = true })
       ?? resp.Body ?? string.Empty;

  /// <summary>Escalar JSON (string, numero, bool) como string invariante, ou null.</summary>
  public static string? Scalar(JsonNode? node)
  {
    if (node is not JsonValue v) return null;
    if (v.TryGetValue<string>(out var s)) return s;
    if (v.TryGetValue<double>(out var d))
      return d == Math.Floor(d) && !double.IsInfinity(d)
        ? ((long)d).ToString(CultureInfo.InvariantCulture)
        : d.ToString(CultureInfo.InvariantCulture);
    if (v.TryGetValue<bool>(out var b)) return b ? "true" : "false";
    return v.ToJsonString().Trim('"');
  }
}
