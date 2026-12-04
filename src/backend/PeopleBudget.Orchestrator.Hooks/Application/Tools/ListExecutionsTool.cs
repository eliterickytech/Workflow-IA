using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>
/// Lista execucoes com filtros/paginacao (porta do <c>list_executions.py</c>).
/// GET <c>/api/executions?...</c>; <c>--table</c> imprime tabela compacta.
/// Exit: 0 ok (mesmo vazio), 1 falha HTTP, 2 uso/config/token.
/// </summary>
public sealed class ListExecutionsTool(IUserSessionReader sessions, IApiClient api) : ITool
{
  public string Name => "list_executions";

  public int Run(IReadOnlyList<string> argv)
  {
    var args = new ArgList(argv);

    if (!TrackingSupport.HasUsableSession(sessions))
    {
      Console.Error.WriteLine(TrackingSupport.NoTokenMessage);
      return ToolExit.Usage;
    }

    var qs = new List<string>
    {
      $"page={args.GetInt("page", 1)}",
      $"pageSize={args.GetInt("page-size", 20)}",
    };
    AddFilter(qs, "activityId", args.Get("activity-id"));
    AddFilter(qs, "status", args.Get("status"));
    AddFilter(qs, "issue", args.Get("issue"));
    AddFilter(qs, "workflow", args.Get("workflow"));

    var resp = api.Send("GET", $"/api/executions?{string.Join("&", qs)}");

    if (resp.Status == 401)
    {
      Console.Error.WriteLine(TrackingSupport.NoTokenMessage);
      return ToolExit.Usage;
    }
    if (!resp.Ok)
    {
      Console.Error.WriteLine($"[ERRO] list executions falhou: status={resp.Status} err={resp.Error}");
      return ToolExit.Fail;
    }

    if (args.Flag("table"))
      PrintTable(resp.Node());
    else
      Console.WriteLine(TrackingSupport.PrettyJson(resp));

    return ToolExit.Ok;
  }

  private static void AddFilter(List<string> qs, string key, string? value)
  {
    if (!string.IsNullOrWhiteSpace(value))
      qs.Add($"{key}={Uri.EscapeDataString(value)}");
  }

  private static void PrintTable(JsonNode? result)
  {
    var obj = result as JsonObject;
    var items = (obj?["items"] as JsonArray) ?? (result as JsonArray) ?? new JsonArray();

    Console.WriteLine($"{Pad("startedAt", 20)} {Pad("status", 22)} {Pad("workflow", 12)} {Pad("activity", 50)} {Pad("id", 36)}");
    Console.WriteLine(new string('-', 145));

    foreach (var node in items)
    {
      if (node is not JsonObject e) continue;
      var started = Trunc(S(e, "startedAt"), 19);
      var status = S(e, "statusName") ?? S(e, "status") ?? string.Empty;
      var wf = Trunc(S(e, "workflowName"), 11);
      var act = Trunc(S(e, "activityName") ?? S(e, "issue"), 50);
      var id = S(e, "id") ?? string.Empty;
      Console.WriteLine($"{Pad(started, 20)} {Pad(status, 22)} {Pad(wf, 12)} {Pad(act, 50)} {Pad(id, 36)}");
    }

    if (obj is not null)
    {
      var total = S(obj, "total") ?? items.Count.ToString();
      var page = S(obj, "page") ?? "?";
      var ps = S(obj, "pageSize") ?? "?";
      var tp = S(obj, "totalPages") ?? "?";
      Console.WriteLine($"\n[page {page}/{tp}, pageSize={ps}, total={total}]");
    }
    else
    {
      Console.WriteLine($"\n[total={items.Count}]");
    }
  }

  private static string Pad(string s, int width) => (s ?? string.Empty).PadRight(width);

  private static string Trunc(string? s, int max)
    => s is null ? string.Empty : (s.Length <= max ? s : s[..max]);

  private static string? S(JsonObject o, string key)
    => o.TryGetPropertyValue(key, out var node) ? TrackingSupport.Scalar(node) : null;
}
