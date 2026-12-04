using System.Globalization;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>
/// Consulta uma execucao por ID (porta do <c>get_execution.py</c>). GET
/// <c>/api/executions/{id}</c>; <c>--summary</c> imprime resumo humano em vez do
/// JSON. Exit: 0 encontrada, 1 nao encontrada/HTTP, 2 uso/config/token.
/// </summary>
public sealed class GetExecutionTool(IUserSessionReader sessions, IApiClient api) : ITool
{
  public string Name => "get_execution";

  public int Run(IReadOnlyList<string> argv)
  {
    var args = new ArgList(argv);
    var executionId = args.Get("execution-id");
    if (string.IsNullOrWhiteSpace(executionId))
    {
      Console.Error.WriteLine("[ERRO] --execution-id e obrigatorio.");
      return ToolExit.Usage;
    }

    if (!TrackingSupport.HasUsableSession(sessions))
    {
      Console.Error.WriteLine(TrackingSupport.NoTokenMessage);
      return ToolExit.Usage;
    }

    var resp = api.Send("GET", $"/api/executions/{executionId}");

    if (resp.Status == 401)
    {
      Console.Error.WriteLine(TrackingSupport.NoTokenMessage);
      return ToolExit.Usage;
    }
    if (resp.Status == 404)
    {
      Console.Error.WriteLine($"[INFO] execucao '{executionId}' nao encontrada (404).");
      return ToolExit.Fail;
    }
    if (!resp.Ok)
    {
      Console.Error.WriteLine($"[ERRO] get execution falhou: status={resp.Status} err={resp.Error}");
      return ToolExit.Fail;
    }

    if (args.Flag("summary"))
      PrintSummary(resp.Json());
    else
      Console.WriteLine(TrackingSupport.PrettyJson(resp));

    return ToolExit.Ok;
  }

  private static void PrintSummary(JsonObject? e)
  {
    if (e is null) { Console.WriteLine("(resposta vazia)"); return; }

    var bar = new string('=', 70);
    Console.WriteLine(bar);
    Console.WriteLine($"  id            : {S(e, "id")}");
    Console.WriteLine($"  status        : {S(e, "status")} ({S(e, "statusName")})");
    Console.WriteLine($"  activity      : {S(e, "activityName") ?? S(e, "activity")}");
    Console.WriteLine($"  activityId    : {S(e, "activityId")}");
    Console.WriteLine($"  workflow      : {S(e, "workflowName") ?? S(e, "workflowId")}");
    Console.WriteLine($"  startedAt     : {S(e, "startedAt")}");
    Console.WriteLine($"  completedAt   : {S(e, "completedAt")}");
    Console.WriteLine($"  duration      : {S(e, "duration")}");
    Console.WriteLine($"  totalTokens   : {S(e, "totalTokens")}");
    Console.WriteLine($"  totalCostUsd  : {S(e, "totalCostUsd")}");
    Console.WriteLine($"  finalVerdict  : {S(e, "finalVerdict")}");
    if (S(e, "failureReason") is { Length: > 0 } fr)
      Console.WriteLine($"  failureReason : {fr}");
    if (S(e, "approvalFeedback") is { Length: > 0 } af)
      Console.WriteLine($"  approvalFeedback: {af}");

    var runs = e["stepRuns"] as JsonArray ?? new JsonArray();
    Console.WriteLine($"  stepRuns      : {runs.Count} executados");
    for (var i = 0; i < Math.Min(runs.Count, 10); i++)
    {
      if (runs[i] is not JsonObject s) continue;
      var ended = S(s, "endedAt") ?? "(em andamento)";
      var agent = (S(s, "agentName") ?? string.Empty).PadRight(24);
      var cost = double.TryParse(S(s, "costUsd"), NumberStyles.Any, CultureInfo.InvariantCulture, out var c)
        ? c.ToString("F4", CultureInfo.InvariantCulture) : "0.0000";
      Console.WriteLine($"    [{i}] order={S(s, "stepOrder")} agent={agent} "
        + $"start={S(s, "startedAt")} end={ended} cost=${cost}");
    }
    if (runs.Count > 10)
      Console.WriteLine($"    ... (+{runs.Count - 10} mais)");
    Console.WriteLine(bar);
  }

  private static string? S(JsonObject o, string key)
    => o.TryGetPropertyValue(key, out var node) ? TrackingSupport.Scalar(node) : null;
}
