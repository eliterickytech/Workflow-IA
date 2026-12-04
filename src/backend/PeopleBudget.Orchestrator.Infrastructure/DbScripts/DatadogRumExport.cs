using System.Globalization;
using System.Text.Json;
using MongoDB.Bson;
using PeopleBudget.Orchestrator.Application.Interfaces.DbScripts;
using PeopleBudget.Orchestrator.Application.Models.DbScripts;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Infrastructure.DbScripts;

public static class DatadogRumExport
{
  private static readonly TimeZoneInfo Brasilia = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

  public static async Task<DbScriptRunFile> WriteAsync(IDatadogRumClient client, DbScriptRun run,
    DbScriptStep step, DatadogRumDefinition definition, Action<long> start, Func<Task> advance, CancellationToken ct)
  {
    definition = definition.Until(run.CreatedAt);
    var expected = await CountAsync(client, run, definition, ct);
    start(expected);
    var first = TimeZoneInfo.ConvertTimeFromUtc(definition.From, Brasilia);
    var last = TimeZoneInfo.ConvertTimeFromUtc(definition.To, Brasilia);
    var name = $"acessos-trho-views-{first:yyyy-MM-dd}_a_{last:yyyy-MM-dd}-{run.Id:N}.csv";
    var path = Path.Combine(run.OutputDirectory, name);
    var temporary = path + ".partial";
    var seen = new HashSet<string>(StringComparer.Ordinal);
    var cursors = new HashSet<string>(StringComparer.Ordinal);
    long rows = 0;
    string? cursor = null;
    try
    {
      await using (var csv = new DbScriptCsvWriter(temporary, step.Columns))
      {
        if (expected > 0)
          do
          {
            ct.ThrowIfCancellationRequested();
            var pageArguments = Arguments(definition);
            pageArguments["sort"] = "timestamp";
            pageArguments["limit"] = 100;
            pageArguments["max_tokens"] = 100_000;
            pageArguments["detailed_output"] = true;
            if (cursor is not null) pageArguments["cursor"] = cursor;
            var page = await client.CallAsync(run.RequestedBy, run.ProjectId, DatadogRumClient.SearchTool, pageArguments, ct);
            var events = Events(page);
            foreach (var item in events.EnumerateArray())
            {
              var (id, row) = Row(item, definition);
              if (!seen.Add(id)) continue;
              await csv.WriteAsync(row);
              await advance();
            }
            cursor = Text(page, "next_cursor") ?? Text(page, "meta", "page", "after");
            var hasMore = At(page, "has_more") is { ValueKind: JsonValueKind.True };
            if (hasMore && string.IsNullOrWhiteSpace(cursor))
              throw new DomainException("O MCP Datadog informou mais eventos sem cursor de continuacao.");
            if (!string.IsNullOrWhiteSpace(cursor) && !cursors.Add(cursor))
              throw new DomainException("O MCP Datadog repetiu um cursor. A extracao foi interrompida para evitar repeticao.");
          } while (!string.IsNullOrWhiteSpace(cursor));
        rows = csv.Rows;
      }
      var confirmed = await CountAsync(client, run, definition, ct);
      start(confirmed);
      if (rows != confirmed)
        throw new DomainException($"Conferencia Datadog divergente no periodo fixado: {rows} views unicas exportadas; contagem inicial {expected}, contagem final {confirmed}. Nenhum CSV final foi publicado.");
      ct.ThrowIfCancellationRequested();
      File.Move(temporary, path, overwrite: false);
      return new DbScriptRunFile(step.Id, path, rows, "extraction");
    }
    finally { if (File.Exists(temporary)) File.Delete(temporary); }
  }

  private static async Task<long> CountAsync(IDatadogRumClient client, DbScriptRun run, DatadogRumDefinition definition, CancellationToken ct)
  {
    var arguments = Arguments(definition);
    arguments["computes"] = new[] { new { field = "*", aggregation = "COUNT", output = "export_total" } };
    arguments["max_tokens"] = 2000;
    var count = await client.CallAsync(run.RequestedBy, run.ProjectId, DatadogRumClient.CountTool, arguments, ct);
    var total = Count(count) ?? throw new DomainException("O MCP Datadog nao informou a contagem total do periodo.");
    if (total < 0) throw new DomainException("Contagem Datadog invalida.");
    return total;
  }

  private static Dictionary<string, object> Arguments(DatadogRumDefinition definition) => new()
  {
    ["query"] = definition.Query, ["from"] = definition.From.ToString("O", CultureInfo.InvariantCulture),
    ["to"] = definition.To.ToString("O", CultureInfo.InvariantCulture),
  };

  private static long? Count(JsonElement element)
  {
    if (element.ValueKind == JsonValueKind.Object)
      foreach (var property in element.EnumerateObject())
      {
        if (property.Name == "export_total" && property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetInt64(out var value)) return value;
        if (Count(property.Value) is { } nested) return nested;
      }
    if (element.ValueKind == JsonValueKind.Array)
      foreach (var child in element.EnumerateArray()) if (Count(child) is { } nested) return nested;
    return null;
  }

  private static JsonElement Events(JsonElement page)
  {
    if (page.ValueKind == JsonValueKind.Array) return page;
    foreach (var key in new[] { "events", "data" })
      if (At(page, key) is { ValueKind: JsonValueKind.Array } events) return events;
    throw new DomainException("O MCP Datadog nao retornou a lista estruturada de eventos RUM.");
  }

  private static (string Id, BsonDocument Document) Row(JsonElement item, DatadogRumDefinition definition)
  {
    var outer = At(item, "attributes") ?? At(item, "event") ?? item;
    var attributes = At(outer, "attributes") ?? At(outer, "custom") ?? outer;
    if (!string.Equals(Text(attributes, "usr", "tenantId"), definition.TenantId, StringComparison.Ordinal))
      throw new DomainException($"O MCP Datadog retornou um evento fora do tenant {definition.TenantName}. Nenhum CSV final foi publicado.");
    var id = Text(attributes, "view", "id") ?? Text(item, "id")
      ?? throw new DomainException("Evento RUM sem identificador: nao e possivel evitar duplicacoes.");
    var rawTime = At(outer, "timestamp") ?? At(item, "timestamp");
    DateTime timestamp;
    if (rawTime is { ValueKind: JsonValueKind.Number } number && number.TryGetInt64(out var epoch))
      timestamp = DateTimeOffset.FromUnixTimeMilliseconds(epoch).UtcDateTime;
    else if (rawTime is { ValueKind: JsonValueKind.String } text && DateTimeOffset.TryParse(text.GetString(),
      CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)) timestamp = parsed.UtcDateTime;
    else throw new DomainException("Evento RUM sem data valida.");
    if (timestamp < definition.From || timestamp > definition.To)
      throw new DomainException("O MCP Datadog retornou um evento fora do periodo solicitado.");
    BsonValue Value(params string[] names) => Text(attributes, names) is { } value ? new BsonString(value) : BsonNull.Value;
    BsonValue spent = BsonNull.Value;
    if (At(attributes, "view", "time_spent") is { ValueKind: JsonValueKind.Number } time && time.TryGetDouble(out var nanoseconds))
      spent = new BsonDouble(Math.Round(nanoseconds / 1_000_000_000d, MidpointRounding.AwayFromZero));
    return (id, new BsonDocument
    {
      { "data_hora_brt", TimeZoneInfo.ConvertTimeFromUtc(timestamp, Brasilia).ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture) },
      { "usuario", Value("usr", "name") }, { "email", Value("usr", "email") },
      { "tenant_id", Value("usr", "tenantId") }, { "tela", Value("view", "name") },
      { "url_path", Value("view", "url_path") }, { "tempo_na_tela_s", spent }, { "sessao_id", Value("session", "id") }
    });
  }

  private static JsonElement? At(JsonElement element, params string[] names)
  {
    foreach (var name in names)
    {
      if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var next)) return null;
      element = next;
    }
    return element;
  }

  private static string? Text(JsonElement element, params string[] names)
    => At(element, names) is { ValueKind: JsonValueKind.String } value && !string.IsNullOrEmpty(value.GetString()) ? value.GetString() : null;
}
