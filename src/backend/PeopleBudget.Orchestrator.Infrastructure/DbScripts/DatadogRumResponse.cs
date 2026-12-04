using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Infrastructure.DbScripts;

/// <summary>
/// Le os blocos de dados do MCP. Count representa o total da consulta, nao o tamanho da pagina;
/// a integridade do CSV e conferida pelo exportador apos percorrer todos os cursores.
/// </summary>
public static class DatadogRumResponse
{
  public static JsonElement Parse(string text, string tool)
  {
    try { using var document = JsonDocument.Parse(text); return document.RootElement.Clone(); }
    catch (JsonException) { }
    var metadata = Block(text, "METADATA");
    if (metadata is null) throw new DomainException("O MCP Datadog retornou um formato de resposta nao reconhecido.");
    string? Meta(string name) => MetadataValue(metadata, name);
    var output = new JsonObject();
    if (tool == DatadogRumClient.CountTool)
    {
      var rows = (Block(text, "TSV_DATA") ?? "").Trim().Split('\n', StringSplitOptions.RemoveEmptyEntries);
      if (rows.Length == 1 && Meta("total_buckets") == "0") output["export_total"] = 0;
      else if (rows.Length == 2)
      {
        var headers = rows[0].TrimEnd('\r').Split('\t');
        var values = rows[1].TrimEnd('\r').Split('\t');
        var index = Array.FindIndex(headers, h => h is "export_total" or "total");
        if (index < 0 || index >= values.Length || !long.TryParse(values[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out var total))
          throw new DomainException("Contagem RUM ausente na resposta MCP.");
        output["export_total"] = total;
      }
      else throw new DomainException("A contagem MCP precisa retornar um total sem agrupamentos.");
    }
    else
    {
      var countText = Meta("count");
      long count = 0;
      if ((countText is not null && (!long.TryParse(countText, NumberStyles.None, CultureInfo.InvariantCulture, out count) || count < 0))
        || !bool.TryParse(Meta("has_more"), out var hasMore))
        throw new DomainException("O MCP Datadog retornou metadados RUM invalidos; a extracao nao sera considerada completa.");
      var json = Block(text, "JSON_DATA")?.Trim();
      if (string.IsNullOrEmpty(json))
      {
        if (countText != "0") throw new DomainException("O MCP Datadog informou eventos sem fornecer os dados.");
        output["events"] = new JsonArray();
      }
      else
      {
        try
        {
          output["events"] = Events(json);
        }
        catch (JsonException) { throw new DomainException("Os eventos RUM do MCP nao formam um JSON valido; a extracao nao sera considerada completa."); }
      }
      output["has_more"] = hasMore;
      output["next_cursor"] = Meta("next_cursor");
      if (output["events"] is JsonArray events)
      {
        if (countText is not null && count < events.Count)
          throw new DomainException("O MCP Datadog retornou mais eventos que o total informado. A extracao nao sera considerada completa.");
        var displayed = Meta("displayed_items");
        if (displayed is not null && (!long.TryParse(displayed, NumberStyles.None, CultureInfo.InvariantCulture, out var pageCount) || pageCount != events.Count))
          throw new DomainException("O MCP Datadog retornou um lote incompleto; a quantidade de eventos difere de displayed_items.");
      }
      var truncated = Meta("is_truncated");
      if (truncated is not null && !bool.TryParse(truncated, out _))
        throw new DomainException("O MCP Datadog retornou metadados RUM invalidos para is_truncated.");
      if (string.Equals(truncated, "true", StringComparison.OrdinalIgnoreCase)
        && (!hasMore || string.IsNullOrWhiteSpace(output["next_cursor"]?.GetValue<string>())))
        throw new DomainException("O MCP Datadog truncou a resposta sem permitir continuacao. Nenhum CSV final sera publicado.");
    }
    return JsonSerializer.SerializeToElement(output);
  }

  /// <summary>O envelope MCP usa marcadores de texto, com URLs que nao sao XML valido.</summary>
  private static string? MetadataValue(string metadata, string name)
  {
    var matches = Regex.Matches(metadata, "<" + name + ">([\\s\\S]*?)</" + name + ">",
      RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));
    if (matches.Count == 0)
    {
      if (metadata.Contains("<" + name, StringComparison.Ordinal))
        throw new DomainException("O MCP Datadog retornou metadados RUM incompletos.");
      return null;
    }
    var value = matches[0].Groups[1].Value.Trim();
    if (matches.Count != 1 || value.Contains('<') || value.Contains('>'))
      throw new DomainException("O MCP Datadog retornou metadados RUM ambiguos ou invalidos.");
    return WebUtility.HtmlDecode(value);
  }

  private static JsonArray Events(string json)
  {
    JsonNode? node;
    try { node = JsonNode.Parse(json); }
    catch (JsonException)
    {
      var lines = json.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
      return new JsonArray(lines.Select(line => JsonNode.Parse(line) is JsonObject item ? item : throw new JsonException()).ToArray<JsonNode?>());
    }
    if (node is JsonArray array) return array;
    if (node is JsonObject obj)
    {
      if ((obj["events"] ?? obj["data"]) is JsonArray events) return (JsonArray)events.DeepClone();
      if (obj["id"] is not null) return new JsonArray(obj);
    }
    throw new JsonException();
  }

  private static string? Block(string text, string tag)
  {
    var match = Regex.Match(text, "<" + tag + ">([\\s\\S]*?)</" + tag + ">", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));
    return match.Success ? match.Groups[1].Value : null;
  }
}
