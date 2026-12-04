using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;

namespace PeopleBudget.Orchestrator.Infrastructure.Integrations;

/// <summary>
/// Campo customizado "Desenvolvedor" (bloco People do Jira Server). O id do campo
/// (<c>customfield_NNNNN</c>) vem de <c>Jira:DeveloperField</c>; sem configuracao, e
/// resolvido pelo nome em <c>/rest/api/2/field</c> e guardado em memoria por host.
/// </summary>
public sealed partial class JiraSprintReader
{
  internal const string DeveloperFieldName = "Desenvolvedor";

  private static readonly ConcurrentDictionary<string, string?> DeveloperFieldByHost =
    new(StringComparer.OrdinalIgnoreCase);

  /// <summary>Id do campo Desenvolvedor, ou null quando o Jira nao tem o campo ou a
  /// leitura falhou. Falha de rede nao vai para o cache, para a proxima leitura tentar de novo.</summary>
  private async Task<string?> ResolveDeveloperFieldAsync(
    JiraUserClientFactory.JiraClient client, CancellationToken ct)
  {
    var configured = _configuration["Jira:DeveloperField"];
    if (!string.IsNullOrWhiteSpace(configured)) return configured.Trim();
    if (DeveloperFieldByHost.TryGetValue(client.Host, out var cached)) return cached;

    try
    {
      using var response = await client.Http.GetAsync($"{client.Host}/rest/api/2/field", ct);
      if (!response.IsSuccessStatusCode)
      {
        _logger.LogWarning(
          "JiraSprintReader: lista de campos -> HTTP {Status}. Coluna Desenvolvedor sem o campo.",
          (int)response.StatusCode);
        return null;
      }

      var raw = await response.Content.ReadAsStringAsync(ct);
      var fieldId = FindDeveloperField(JsonNode.Parse(raw) as JsonArray);
      DeveloperFieldByHost[client.Host] = fieldId;
      return fieldId;
    }
    catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "JiraSprintReader: falha ao resolver o campo Desenvolvedor.");
      return null;
    }
  }

  /// <summary>Id do campo customizado cujo nome e "Desenvolvedor", sem diferenciar
  /// maiusculas nem acentos.</summary>
  internal static string? FindDeveloperField(JsonArray? fields) =>
    fields?.OfType<JsonObject>()
      .Where(f => f["custom"]?.GetValue<bool>() != false)
      .FirstOrDefault(f => JiraDevelopmentCompletion.Normalize(f["name"]?.GetValue<string>()) ==
        JiraDevelopmentCompletion.Normalize(DeveloperFieldName))?["id"]?.GetValue<string>();

  /// <summary>Nome do desenvolvedor no campo da issue. Aceita seletor de usuario
  /// (<c>displayName</c>/<c>name</c>), seletor de varios usuarios (primeiro preenchido) e texto.</summary>
  internal static string? ParseDeveloper(JsonObject fields, string? fieldId)
  {
    if (string.IsNullOrWhiteSpace(fieldId)) return null;
    return ParseUserName(fields[fieldId]);
  }

  private static string? ParseUserName(JsonNode? node)
  {
    var name = node switch
    {
      JsonObject user => user["displayName"]?.GetValue<string>() ?? user["name"]?.GetValue<string>(),
      JsonArray users => users.Select(ParseUserName).FirstOrDefault(n => n is not null),
      JsonValue value when value.TryGetValue<string>(out var text) => text,
      _ => null,
    };
    return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
  }
}
