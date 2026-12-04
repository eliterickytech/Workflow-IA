using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>
/// Decide um gate de aprovacao (porta do <c>decide_gate.py</c>). POST
/// <c>/api/executions/{id}/gates/{gateId}/decide</c>. Exit: 0 decidido,
/// 1 falha HTTP/API, 2 uso/config/token.
/// </summary>
public sealed class DecideGateTool(IUserSessionReader sessions, IApiClient api) : ITool
{
  private static readonly string[] Verdicts = ["approved", "rejected", "adjust"];

  public string Name => "decide_gate";

  public int Run(IReadOnlyList<string> argv)
  {
    var args = new ArgList(argv);
    var executionId = args.Get("execution-id");
    var gateId = args.Get("gate-id");
    var verdict = args.Get("verdict");
    var comment = args.Get("comment");

    if (string.IsNullOrWhiteSpace(executionId) || string.IsNullOrWhiteSpace(gateId)
        || string.IsNullOrWhiteSpace(verdict))
    {
      Console.Error.WriteLine("[ERRO] --execution-id, --gate-id e --verdict sao obrigatorios.");
      return ToolExit.Usage;
    }

    if (!Verdicts.Contains(verdict))
    {
      Console.Error.WriteLine($"[ERRO] --verdict invalido '{verdict}' (use approved|rejected|adjust).");
      return ToolExit.Usage;
    }

    if (verdict == "rejected" && string.IsNullOrWhiteSpace(comment))
    {
      Console.Error.WriteLine("[ERRO] --comment e obrigatorio quando --verdict rejected.");
      return ToolExit.Usage;
    }

    if (!TrackingSupport.HasUsableSession(sessions))
    {
      Console.Error.WriteLine(TrackingSupport.NoTokenMessage);
      return ToolExit.Usage;
    }

    var body = new JsonObject { ["verdict"] = verdict, ["comment"] = comment };
    var resp = api.Send("POST", $"/api/executions/{executionId}/gates/{gateId}/decide", body);

    if (resp.Status == 401)
    {
      Console.Error.WriteLine(TrackingSupport.NoTokenMessage);
      return ToolExit.Usage;
    }

    if (!resp.Ok)
    {
      Console.Error.WriteLine($"[ERRO] decide gate falhou: status={resp.Status} err={resp.Error}");
      return ToolExit.Fail;
    }

    Console.WriteLine(TrackingSupport.PrettyJson(resp));
    return ToolExit.Ok;
  }
}
