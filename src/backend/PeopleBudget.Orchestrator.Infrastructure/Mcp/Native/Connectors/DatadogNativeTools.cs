using System.Globalization;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native.Connectors;

public sealed class DatadogNativeTools(NativeConnectorServices services) : NativeConnectorToolSet("datadog")
{
  public static readonly string[] Names = [
    "get_datadog_dashboard", "search_datadog_dashboards", "search_datadog_monitors", "search_datadog_monitor_groups",
    "validate_datadog_monitor", "get_datadog_monitor_templates", "get_monitor_coverage", "create_datadog_monitor",
    "search_datadog_slos", "search_datadog_incidents", "get_datadog_incident", "search_datadog_events",
    "search_datadog_logs", "analyze_datadog_logs", "get_datadog_metric", "get_datadog_metric_context", "search_datadog_metrics",
    "search_datadog_hosts", "search_datadog_entities", "search_datadog_spans", "aggregate_spans", "get_datadog_trace",
    "search_datadog_rum_events", "aggregate_rum_events", "search_datadog_error_tracking_issues", "get_datadog_error_tracking_issue",
    "analyze_datadog_error_tracking_errors", "get_datadog_error_tracking_analytics", "apm_get_service_health",
    "apm_latency_bottleneck_summary", "apm_query_trace", "apm_discover_span_tags", "search_datadog_notebooks",
    "get_datadog_notebook", "create_datadog_notebook", "edit_datadog_notebook"];
  private IReadOnlyList<NativeMcpTool>? _tools;
  public override IReadOnlyList<NativeMcpTool> Tools => _tools ??= CreateCatalog();
  public static IReadOnlyList<NativeMcpTool> CreateCatalog() => Names.Select(name => new NativeMcpTool(name,
    "Datadog REST: " + name + ". Retorna dados reais para analise do agente MAF; preserve o cursor para percorrer todas as paginas.",
    Schema, ConnectorKey: "datadog")).ToArray();
  private const string Schema = """
    {"type":"object","properties":{"query":{"type":"string"},"filter_query":{"type":"string"},"from":{"description":"Inicio ISO 8601, relativo Datadog ou Unix seconds para APIs v1."},"to":{"description":"Fim ISO 8601, relativo Datadog ou Unix seconds para APIs v1."},"start":{"description":"Inicio do intervalo."},"end":{"description":"Fim do intervalo."},"limit":{"type":"integer","minimum":1,"maximum":1000},"cursor":{"type":"string"},"sort":{"type":"string"},"id":{"type":"string"},"dashboard_id":{"type":"string"},"monitor_id":{"type":"string"},"incident_id":{"type":"string"},"issue_id":{"type":"string"},"trace_id":{"type":"string"},"notebook_id":{"type":"string"},"template_id":{"type":"string"},"metric":{"type":"string"},"service":{"type":"string"},"env":{"type":"string"},"body":{"description":"Corpo JSON conforme API Datadog."},"filter":{"type":"object"},"computes":{"type":"array"},"persona":{"type":"string"},"compute":{"description":"Computacoes da API de agregacao."},"group_by":{"type":"array"},"page":{"type":"object"}}}
    """;

  public override async Task<string> InvokeAsync(string toolName, IReadOnlyDictionary<string, object> arguments, CancellationToken ct = default)
  {
    if (!Handles(toolName)) throw new DomainException("Ferramenta Datadog desconhecida.");
    var s = await services.OpenAsync(Key, ct); var a = Arguments(arguments);
    var site = s.Server.Environment.GetValueOrDefault("DATADOG_SITE") ?? "datadoghq.com";
    var headers = new Dictionary<string, string>(); var auth = "Bearer";
    if (s.Token?.TrimStart().StartsWith('{') == true)
    {
      JsonObject token;
      try { token = JsonNode.Parse(s.Token)!.AsObject(); }
      catch (System.Text.Json.JsonException) { throw new DomainException("Credencial Datadog JSON invalida."); }
      headers["DD-API-KEY"] = Required(token, "apiKey", "api_key");
      headers["DD-APPLICATION-KEY"] = Required(token, "applicationKey", "application_key");
      site = Text(token, "site") ?? site; auth = "";
    }
    if (!new[] { "datadoghq.com", "datadoghq.eu", "us3.datadoghq.com", "us5.datadoghq.com", "ap1.datadoghq.com", "ap2.datadoghq.com", "uk1.datadoghq.com", "ddog-gov.com", "us2.ddog-gov.com" }.Contains(site))
      throw new DomainException("Site Datadog nao reconhecido.");
    string from = Text(a, "from", "start") ?? "now-1h";
    string to = Text(a, "to", "end") ?? "now";
    string queryText = Text(a, "query", "filter_query") ?? "*";
    var method = HttpMethod.Get; JsonNode? body = null;
    string path;
    switch (toolName)
    {
      case "get_datadog_dashboard": path = "/api/v1/dashboard/" + Id(a, "dashboard_id", "id"); break;
      case "search_datadog_dashboards": path = "/api/v1/dashboard"; break;
      case "search_datadog_monitors": case "get_monitor_coverage": path = "/api/v1/monitor/search?query=" + E(queryText); break;
      case "search_datadog_monitor_groups": path = "/api/v1/monitor/groups/search?query=" + E(queryText); break;
      case "get_datadog_monitor_templates": path = "/api/v2/monitor/template" + (Text(a, "template_id", "id") is { } template ? "/" + E(template) : ""); break;
      case "validate_datadog_monitor": path = "/api/v1/monitor/validate"; method = HttpMethod.Post; body = Copy(a, "body") ?? throw new DomainException("Informe body do monitor."); break;
      case "create_datadog_monitor": path = "/api/v1/monitor"; method = HttpMethod.Post; body = Copy(a, "body") ?? throw new DomainException("Informe body do monitor."); break;
      case "search_datadog_slos": path = "/api/v1/slo/search?query=" + E(queryText); break;
      case "search_datadog_incidents": path = "/api/v2/incidents/search?query=" + E(queryText); break;
      case "get_datadog_incident": path = "/api/v2/incidents/" + Id(a, "incident_id", "id"); break;
      case "search_datadog_events": path = "/api/v2/events/search"; method = HttpMethod.Post; body = SearchBody(a, from, to, queryText); break;
      case "search_datadog_logs": path = "/api/v2/logs/events/search"; method = HttpMethod.Post; body = SearchBody(a, from, to, queryText); break;
      case "analyze_datadog_logs": path = "/api/v2/logs/analytics/aggregate"; method = HttpMethod.Post; body = AggregateBody(a, from, to, queryText); break;
      case "search_datadog_spans": case "apm_query_trace":
        path = "/api/v2/spans/events/search"; method = HttpMethod.Post;
        body = SearchBody(a, from, to, toolName == "apm_query_trace" ? "trace_id:" + Required(a, "trace_id", "id") : queryText); break;
      case "aggregate_spans": case "apm_latency_bottleneck_summary": case "apm_discover_span_tags":
        path = "/api/v2/spans/analytics/aggregate"; method = HttpMethod.Post; body = AggregateBody(a, from, to, queryText); break;
      case "get_datadog_trace": path = "/api/v2/spans/events/search"; method = HttpMethod.Post; body = SearchBody(a, from, to, "trace_id:" + Required(a, "trace_id", "id")); break;
      case "search_datadog_rum_events": path = "/api/v2/rum/events/search"; method = HttpMethod.Post; body = SearchBody(a, from, to, queryText); break;
      case "aggregate_rum_events": path = "/api/v2/rum/analytics/aggregate"; method = HttpMethod.Post; body = AggregateBody(a, from, to, queryText); break;
      case "search_datadog_error_tracking_issues": case "get_datadog_error_tracking_analytics":
        path = "/api/v2/error-tracking/issues/search"; method = HttpMethod.Post;
        body = Copy(a, "body") ?? new JsonObject { ["data"] = new JsonObject { ["type"] = "search_request", ["attributes"] = new JsonObject { ["query"] = queryText, ["from"] = Milliseconds(a["from"] ?? a["start"]), ["to"] = Milliseconds(a["to"] ?? a["end"]), ["persona"] = Text(a, "persona") ?? "ALL" } } }; break;
      case "get_datadog_error_tracking_issue": case "analyze_datadog_error_tracking_errors": path = "/api/v2/error-tracking/issues/" + Id(a, "issue_id", "id"); break;
      case "get_datadog_metric": case "apm_get_service_health": path = "/api/v1/query?from=" + Unix(a["from"] ?? a["start"]) + "&to=" + Unix(a["to"] ?? a["end"]) + "&query=" + E(Required(a, "query")); break;
      case "get_datadog_metric_context": path = "/api/v1/metrics/" + Id(a, "metric"); break;
      case "search_datadog_metrics": path = "/api/v1/search?q=" + E("metrics:" + queryText); break;
      case "search_datadog_hosts": path = "/api/v1/hosts?filter=" + E(queryText); break;
      case "search_datadog_entities": path = "/api/v2/catalog/entity?filter[query]=" + E(queryText); break;
      case "search_datadog_notebooks": path = "/api/v1/notebooks?query=" + E(queryText); break;
      case "get_datadog_notebook": path = "/api/v1/notebooks/" + Id(a, "notebook_id", "id"); break;
      case "create_datadog_notebook": path = "/api/v1/notebooks"; method = HttpMethod.Post; body = Copy(a, "body") ?? throw new DomainException("Informe body do notebook."); break;
      case "edit_datadog_notebook": path = "/api/v1/notebooks/" + Id(a, "notebook_id", "id"); method = HttpMethod.Put; body = Copy(a, "body") ?? throw new DomainException("Informe body do notebook."); break;
      default: throw new DomainException("Operacao Datadog nao implementada.");
    }
    var result = await services.SendAsync(s, method, "https://api." + site + path, body, ct, auth, headers);
    if (a["computes"] is JsonArray aliases && toolName is "aggregate_rum_events" or "aggregate_spans" or "analyze_datadog_logs")
    {
      var document = JsonNode.Parse(result);
      if (document?["data"]?["buckets"] is JsonArray buckets)
        foreach (var bucket in buckets)
          if (bucket?["computes"] is JsonObject values)
            for (var i = 0; i < aliases.Count; i++)
              if (aliases[i]?["output"]?.ToString() is { Length: > 0 } alias && values["c" + i] is { } value) values[alias] = value.DeepClone();
      return document?.ToJsonString() ?? result;
    }
    return result;
  }

  private static JsonNode SearchBody(JsonObject a, string from, string to, string query)
    => Copy(a, "body") ?? new JsonObject { ["filter"] = Copy(a, "filter") ?? new JsonObject { ["from"] = from, ["to"] = to, ["query"] = query },
      ["sort"] = Text(a, "sort") ?? "timestamp", ["page"] = Copy(a, "page") ?? new JsonObject { ["limit"] = Copy(a, "limit") ?? JsonValue.Create(100), ["cursor"] = Copy(a, "cursor") } };
  private static JsonNode AggregateBody(JsonObject a, string from, string to, string query)
    => Copy(a, "body") ?? new JsonObject { ["filter"] = Copy(a, "filter") ?? new JsonObject { ["from"] = from, ["to"] = to, ["query"] = query },
      ["compute"] = Compute(a), ["group_by"] = Copy(a, "group_by") ?? new JsonArray() };
  private static JsonArray Compute(JsonObject a)
  {
    if (a["compute"] is JsonArray native) return native.DeepClone().AsArray();
    if (a["compute"] is JsonObject single) return new JsonArray(single.DeepClone());
    if (a["computes"] is JsonArray legacy) return new JsonArray(legacy.Select(item => {
      var value = item!.AsObject(); var compute = new JsonObject { ["aggregation"] = Required(value, "aggregation").ToLowerInvariant(), ["type"] = Text(value, "type") ?? "total" };
      if (Text(value, "field", "metric") is { } field && field != "*") compute["metric"] = field;
      return (JsonNode?)compute;
    }).ToArray());
    return new JsonArray(new JsonObject { ["aggregation"] = "count", ["type"] = "total" });
  }
  private static long Milliseconds(JsonNode? value)
  {
    if (long.TryParse(value?.ToString(), out var number)) return number;
    if (DateTimeOffset.TryParse(value?.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)) return date.ToUnixTimeMilliseconds();
    throw new DomainException("Informe from/to em Unix milliseconds ou ISO 8601 para Error Tracking.");
  }
  private static string Unix(JsonNode? value)
  {
    var text = value?.ToString();
    if (long.TryParse(text, out var number)) return number.ToString(CultureInfo.InvariantCulture);
    if (DateTimeOffset.TryParse(text, out var date)) return date.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
    throw new DomainException("Informe from/to em Unix seconds ou ISO 8601 para a consulta de metricas.");
  }
}
