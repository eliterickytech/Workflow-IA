using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Audit;

/// <summary>
/// Inferencia pura (sem banco) do contexto HTTP de um evento de auditoria: rota normalizada,
/// alvo e execucao/atividade citadas pela rota, query redigida, perfil do ator pelos claims e
/// leitura pontual de campos do corpo JSON. A consulta a banco (nome do alvo, ISSUE da
/// execucao) fica no resolvedor da Infrastructure, com cache; aqui so o que a requisicao ja diz.
///
/// <para>Regra do alvo: a entidade afetada e o ULTIMO par recurso/id da rota
/// (<c>/api/projects/{p}/subprojects/{s}</c> afeta o subprojeto). Sem id na rota, o tipo e o
/// primeiro recurso depois de <c>/api</c> e o id vem do corpo da resposta (criacao). Rotas de
/// <c>/api/auth</c> afetam o usuario que entra.</para>
/// </summary>
public static class AuditHttpInference
{
  /// <summary>Claim do perfil canonico no JWT (espelha <c>ProfileResolver.ProfileClaimType</c>).</summary>
  public const string ProfileClaimType = "profile";

  /// <summary>Code gravado como perfil quando o token e de Administrador Global.</summary>
  public const string GlobalAdministratorCode = "administrador-global";

  /// <summary>Limite de caminho e query gravados.</summary>
  public const int MaxPathLength = 2048;

  private static readonly Regex IdSegment =
    new(@"^([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}|\d+)$", RegexOptions.Compiled);

  private static readonly string[] LabelFields = { "name", "displayName", "title", "activityName", "email", "code", "slug", "key" };

  /// <summary>Segmento de rota e um id (Guid ou numero)?</summary>
  public static bool IsIdSegment(string? segment)
    => !string.IsNullOrEmpty(segment) && IdSegment.IsMatch(segment);

  /// <summary>Caminho com os ids trocados por <c>{id}</c>: agrupa chamadas iguais.</summary>
  public static string NormalizeRoute(string? path)
    => "/" + string.Join('/', Split(path).Select(s => IsIdSegment(s) ? "{id}" : s));

  /// <summary>Pares (recurso, id) na ordem da rota; o recurso em minusculas.</summary>
  public static IReadOnlyList<(string Resource, string Id)> ResourcePairs(string? path)
  {
    var segments = Split(path);
    var pairs = new List<(string, string)>();
    for (var i = 0; i < segments.Length - 1; i++)
      if (!IsIdSegment(segments[i]) && IsIdSegment(segments[i + 1]))
        pairs.Add((segments[i].ToLowerInvariant(), segments[i + 1]));
    return pairs;
  }

  /// <summary>Id do ultimo par da rota com o recurso pedido (ex.: "executions"), ou null.</summary>
  public static string? IdFromRoute(string? path, string resource)
  {
    string? found = null;
    foreach (var (r, id) in ResourcePairs(path))
      if (string.Equals(r, resource, StringComparison.OrdinalIgnoreCase))
        found = id;
    return found;
  }

  /// <summary>Tipo e id da entidade afetada, so pela rota (ver regra no sumario da classe).</summary>
  public static (string? Type, string? Id) TargetFromRoute(string? path)
  {
    var segments = Split(path);
    var start = segments.Length > 0 && segments[0].Equals("api", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
    if (start >= segments.Length) return (null, null);
    if (segments[start].Equals("auth", StringComparison.OrdinalIgnoreCase)) return ("user", null);

    var pairs = ResourcePairs(path);
    if (pairs.Count > 0)
    {
      var (resource, id) = pairs[pairs.Count - 1];
      return (Singularize(resource), id);
    }
    return IsIdSegment(segments[start]) ? (null, null) : (Singularize(segments[start]), null);
  }

  /// <summary>Plural de recurso REST para o tipo no singular (activities -> activity).</summary>
  public static string Singularize(string resource)
  {
    var r = resource.Trim().ToLowerInvariant();
    if (r.Length > 3 && r.EndsWith("ies", StringComparison.Ordinal)) return r[..^3] + "y";
    if (r.Length > 4 && (r.EndsWith("sses", StringComparison.Ordinal) || r.EndsWith("uses", StringComparison.Ordinal))) return r[..^2];
    if (r.Length > 1 && r.EndsWith('s') && !r.EndsWith("ss", StringComparison.Ordinal)) return r[..^1];
    return r;
  }

  /// <summary>Valor de um parametro da query (sem o '?'), ignorando caixa do nome.</summary>
  public static string? QueryValue(string? queryString, string name)
  {
    foreach (var (key, value) in QueryPairs(queryString))
      if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
        return string.IsNullOrWhiteSpace(value) ? null : value;
    return null;
  }

  /// <summary>Query sem o '?', com o valor de parametro sensivel (token, apiKey...) trocado
  /// por <c>***</c> e limitada a <see cref="MaxPathLength"/>. Null quando vazia.</summary>
  public static string? RedactQuery(string? queryString)
  {
    var raw = (queryString ?? string.Empty).TrimStart('?');
    if (raw.Length == 0) return null;
    var parts = raw.Split('&', StringSplitOptions.RemoveEmptyEntries).Select(part =>
    {
      var idx = part.IndexOf('=');
      var key = idx < 0 ? part : part[..idx];
      return AuditJsonRedactor.IsSensitiveKey(Unescape(key)) ? $"{key}={AuditJsonRedactor.Mask}" : part;
    });
    var redacted = string.Join('&', parts);
    return redacted.Length > MaxPathLength ? redacted[..MaxPathLength] : redacted;
  }

  /// <summary>
  /// Le um campo de texto (ou numero) do JSON seguindo o caminho de propriedades, ignorando
  /// caixa: <c>JsonString(body, "user", "id")</c>. Null quando o texto nao e JSON, o caminho
  /// nao existe ou o valor nao e escalar.
  /// </summary>
  public static string? JsonString(string? json, params string[] path)
  {
    if (string.IsNullOrWhiteSpace(json)) return null;
    var trimmed = json.TrimStart();
    if (!trimmed.StartsWith('{')) return null;
    try
    {
      using var doc = JsonDocument.Parse(json);
      var element = doc.RootElement;
      foreach (var name in path)
      {
        if (element.ValueKind != JsonValueKind.Object || !TryGetProperty(element, name, out element))
          return null;
      }
      return element.ValueKind switch
      {
        JsonValueKind.String => NullIfBlank(element.GetString()),
        JsonValueKind.Number => element.GetRawText(),
        _ => null,
      };
    }
    catch (JsonException)
    {
      return null;
    }
  }

  /// <summary>Primeiro campo legivel do topo do JSON (name, displayName, title, email, code...).</summary>
  public static string? LabelFromJson(string? json)
  {
    foreach (var field in LabelFields)
      if (JsonString(json, field) is { } label)
        return label;
    return null;
  }

  /// <summary>
  /// Perfil do ator pelos claims do token: o perfil canonico (claim <c>profile</c>), o
  /// Administrador Global (claim <c>globalAdmin</c>) e, so na falta dos dois, a role tecnica
  /// (admin/user/api-user) — que sozinha nao diz o papel da pessoa no projeto.
  /// </summary>
  public static IReadOnlyList<string> RolesFromClaims(IEnumerable<Claim>? claims)
  {
    var list = claims?.ToList() ?? new List<Claim>();
    var roles = new List<string>();
    var profile = list.FirstOrDefault(c => c.Type == ProfileClaimType)?.Value;
    if (!string.IsNullOrWhiteSpace(profile)) roles.Add(profile.Trim().ToLowerInvariant());
    if (list.Any(c => c.Type == "globalAdmin" && string.Equals(c.Value, "true", StringComparison.OrdinalIgnoreCase)))
      roles.Add(GlobalAdministratorCode);
    if (roles.Count == 0)
    {
      foreach (var c in list.Where(c => c.Type == ClaimTypes.Role || c.Type == "role"))
        if (!string.IsNullOrWhiteSpace(c.Value)) roles.Add(c.Value.Trim().ToLowerInvariant());
    }
    return roles.Distinct(StringComparer.Ordinal).ToList();
  }

  /// <summary>
  /// Perfil de quem acabou de entrar, lido da resposta do login (<c>user.roles[].code</c> e
  /// <c>user.isGlobalAdmin</c>): no login ainda nao ha token na requisicao para ler claims.
  /// </summary>
  public static IReadOnlyList<string> RolesFromLoginResponse(string? json)
  {
    var roles = new List<string>();
    if (string.IsNullOrWhiteSpace(json) || !json.TrimStart().StartsWith('{')) return roles;
    try
    {
      using var doc = JsonDocument.Parse(json);
      if (!TryGetProperty(doc.RootElement, "user", out var user) || user.ValueKind != JsonValueKind.Object)
        return roles;
      if (TryGetProperty(user, "roles", out var list) && list.ValueKind == JsonValueKind.Array)
      {
        foreach (var role in list.EnumerateArray())
        {
          if (role.ValueKind != JsonValueKind.Object) continue;
          var code = (TryGetProperty(role, "code", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() : null)
                     ?? (TryGetProperty(role, "name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null);
          if (!string.IsNullOrWhiteSpace(code)) roles.Add(code.Trim().ToLowerInvariant());
        }
      }
      if (TryGetProperty(user, "isGlobalAdmin", out var ga) && ga.ValueKind == JsonValueKind.True)
        roles.Add(GlobalAdministratorCode);
    }
    catch (JsonException)
    {
      return new List<string>();
    }
    return roles.Distinct(StringComparer.Ordinal).ToList();
  }

  private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
  {
    if (element.TryGetProperty(name, out value)) return true;
    foreach (var property in element.EnumerateObject())
    {
      if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
      {
        value = property.Value;
        return true;
      }
    }
    value = default;
    return false;
  }

  private static IEnumerable<(string Key, string Value)> QueryPairs(string? queryString)
  {
    var raw = (queryString ?? string.Empty).TrimStart('?');
    if (raw.Length == 0) yield break;
    foreach (var part in raw.Split('&', StringSplitOptions.RemoveEmptyEntries))
    {
      var idx = part.IndexOf('=');
      yield return idx < 0
        ? (Unescape(part), string.Empty)
        : (Unescape(part[..idx]), Unescape(part[(idx + 1)..]));
    }
  }

  private static string Unescape(string value)
  {
    try
    {
      return Uri.UnescapeDataString(value.Replace('+', ' '));
    }
    catch (UriFormatException)
    {
      return value;
    }
  }

  private static string? NullIfBlank(string? value)
    => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

  private static string[] Split(string? path)
    => (path ?? string.Empty).Split('/', StringSplitOptions.RemoveEmptyEntries);
}
