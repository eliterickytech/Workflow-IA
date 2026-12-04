using System.Text;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>
/// Auditor de activities (porta de <c>audit_activities.py</c>): para cada activity
/// aplica as regras A-E de <see cref="AuditRules"/> — cadastro, subprojetos,
/// execucao linkada, linha do tempo e coincidencia (denormalizacao). Coleta os
/// dados via <see cref="IApiClient"/> (Bearer): GET <c>/api/activities</c> paginado,
/// GET <c>/api/executions/{id}</c> por activity e, so com <c>--fix-denorm</c>,
/// PUT <c>/api/activities/{id}/resync-from-execution</c>. Imprime relatorio,
/// opcionalmente grava CSV. Args: <c>--report</c> (default se nada), <c>--csv [path]</c>,
/// <c>--fix-denorm</c>. Exit: 0 ok, 1 sem activities (API offline), 2 sem token/config.
/// </summary>
public sealed class AuditActivitiesTool(IUserSessionReader sessions, IApiClient api, IProjectPaths paths) : ITool
{
  private const int PageSize = 100;
  private const int MaxPages = 50;

  public string Name => "audit_activities";

  public int Run(IReadOnlyList<string> argv)
  {
    var args = new ArgList(argv);
    var doReport = args.Flag("report");
    var csvRequested = args.Has("csv");
    var csvValue = args.Get("csv");
    var doFix = args.Flag("fix-denorm");

    if (!doReport && !csvRequested && !doFix)
      doReport = true;

    if (!TrackingSupport.HasUsableSession(sessions))
    {
      Console.Error.WriteLine(TrackingSupport.NoTokenMessage);
      return ToolExit.Usage;
    }

    var activities = ListActivities();
    if (activities.Count == 0)
    {
      Console.WriteLine("  Nenhuma activity retornada pela API (ou API offline).");
      return ToolExit.Fail;
    }

    Console.WriteLine($"  Analisando {activities.Count} activities...");
    var results = new List<AuditResult>(activities.Count);
    foreach (var activity in activities)
      results.Add(CheckActivity(activity));

    if (doReport)
      RenderReport(results);
    if (csvRequested)
      WriteCsv(results, csvValue ?? $"data/{paths.Slug}/out/audit.csv");
    if (doFix)
      FixDenorm(results);

    return ToolExit.Ok;
  }

  /// <summary>Aplica A/B (locais) e, havendo lastExecutionId, coleta a execution para C/D/E.</summary>
  private AuditResult CheckActivity(JsonObject activity)
  {
    var code = AuditRules.Scalar(activity["code"]) ?? "?";
    var id = AuditRules.Scalar(activity["id"]) ?? "?";

    var result = new AuditResult { Id = id, Code = code };
    result.Findings.AddRange(AuditRules.CheckActivityBasics(activity));

    JsonObject? execData = null;
    var lastExecId = AuditRules.Scalar(activity["lastExecutionId"]);
    if (!string.IsNullOrEmpty(lastExecId))
    {
      var resp = api.Send("GET", $"/api/executions/{lastExecId}");
      if (resp.Status == 404)
      {
        result.Findings.Add("C:exec-not-found");
      }
      else
      {
        var node = resp.Node();
        if (resp.Status >= 400 || node is null)
          result.Findings.Add($"C:exec-fetch-error-{resp.Status}");
        else
          execData = node as JsonObject;
      }
    }

    if (execData is { Count: 0 })
      execData = null;

    if (execData is not null)
    {
      result.Findings.AddRange(AuditRules.CheckExecutionTimelineAndDenorm(activity, execData));
      result.Exec = AuditRules.Summarize(execData);
    }

    return result;
  }

  /// <summary>Lista todas as activities, paginando ate esvaziar (teto de <see cref="MaxPages"/>).</summary>
  private List<JsonObject> ListActivities()
  {
    var all = new List<JsonObject>();
    var page = 1;
    while (true)
    {
      var resp = api.Send("GET", $"/api/activities?page={page}&pageSize={PageSize}");
      var obj = resp.Json();
      if (resp.Status >= 400 || obj is null)
        break;

      var items = (obj["items"] as JsonArray) ?? (obj["data"] as JsonArray);
      if (items is null || items.Count == 0)
        break;

      foreach (var node in items)
        if (node is JsonObject activity)
          all.Add(activity);

      if (items.Count < PageSize)
        break;
      page++;
      if (page > MaxPages)
        break;
    }
    return all;
  }

  private static void RenderReport(IReadOnlyList<AuditResult> results)
  {
    var total = results.Count;
    var noSubs = results.Count(r => r.Findings.Contains("B:no-subprojects"));
    var noExec = results.Count(r => r.Exec is null && !r.Findings.Contains("C:exec-not-found"));
    var emptyTl = results.Count(r => r.Findings.Contains("D:empty-timeline"));
    var mismatch = results.Count(r => AuditRules.HasDenormFinding(r.Findings));
    var clean = results.Count(r => r.Findings.Count == 0);

    var bar = new string('=', 72);
    Console.WriteLine();
    Console.WriteLine(bar);
    Console.WriteLine($"  Auditoria de activities - {total} total");
    Console.WriteLine(bar);
    Console.WriteLine($"  [OK]  Sem nenhum apontamento : {clean}");
    Console.WriteLine($"  [!]   Sem subprojetos        : {noSubs}");
    Console.WriteLine($"  [!]   Sem execucao linkada   : {noExec}");
    Console.WriteLine($"  [!]   Timeline vazia         : {emptyTl}");
    Console.WriteLine($"  [!]   Denormalizacao errada  : {mismatch}");
    Console.WriteLine(bar);

    var problems = results.Where(r => r.Findings.Count > 0).ToList();
    if (problems.Count == 0)
    {
      Console.WriteLine("  Nenhuma activity com apontamentos. Tudo limpo.");
      return;
    }

    Console.WriteLine();
    Console.WriteLine($"  {problems.Count} activity(ies) com apontamentos:");
    Console.WriteLine();
    foreach (var r in problems)
    {
      var codes = string.Join(" | ", r.Findings);
      Console.WriteLine($"  {r.Code.PadRight(22)}  {codes}");
      if (r.Exec is { } e)
        Console.WriteLine($"    exec={e.Id} status={e.Status} stepRuns={e.StepRuns} planned={e.PlannedSteps} actions={e.Actions}");
    }

    Console.WriteLine();
    Console.WriteLine("  Legenda:");
    foreach (var (key, desc) in AuditRules.CodeDescriptions)
      Console.WriteLine($"    {key.PadRight(32)}  {desc}");
  }

  private void WriteCsv(IReadOnlyList<AuditResult> results, string requestedPath)
  {
    var full = Path.IsPathRooted(requestedPath) ? requestedPath : Path.Combine(paths.Root, requestedPath);
    var dir = Path.GetDirectoryName(full);
    if (!string.IsNullOrEmpty(dir))
      Directory.CreateDirectory(dir);

    var sb = new StringBuilder();
    AppendCsvRow(sb, "code", "id", "findings", "exec_id", "exec_status", "stepRuns", "plannedSteps", "actions");
    foreach (var r in results)
    {
      var e = r.Exec;
      AppendCsvRow(
        sb,
        r.Code,
        r.Id,
        string.Join(";", r.Findings),
        e?.Id ?? string.Empty,
        e?.Status ?? string.Empty,
        e is null ? string.Empty : e.StepRuns.ToString(),
        e is null ? string.Empty : e.PlannedSteps.ToString(),
        e is null ? string.Empty : e.Actions.ToString());
    }

    File.WriteAllText(full, sb.ToString(), new UTF8Encoding(false));

    var rel = Path.GetRelativePath(paths.Root, full);
    var display = rel.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(rel) ? full : rel;
    Console.WriteLine();
    Console.WriteLine($"  CSV salvo em: {display}");
  }

  private void FixDenorm(IReadOnlyList<AuditResult> results)
  {
    var toFix = results.Where(r => r.Exec is not null && AuditRules.HasDenormFinding(r.Findings)).ToList();
    if (toFix.Count == 0)
    {
      Console.WriteLine("  Nenhuma denormalizacao para corrigir.");
      return;
    }

    Console.WriteLine();
    Console.WriteLine($"  Re-sincronizando {toFix.Count} activity(ies) a partir da execucao...");
    var ok = 0;
    foreach (var r in toFix)
    {
      var resp = api.Send("PUT", $"/api/activities/{r.Id}/resync-from-execution", new JsonObject());
      if (resp.Ok)
      {
        ok++;
        Console.WriteLine($"    [OK]   {r.Code}");
      }
      else
      {
        Console.WriteLine($"    [FAIL] {r.Code} - HTTP {resp.Status} (endpoint inexistente? rodar fix no Mongo)");
      }
    }

    Console.WriteLine();
    Console.WriteLine($"  {ok}/{toFix.Count} corrigidas.");
  }

  /// <summary>Escreve uma linha CSV escapando virgula/aspas/quebra como o <c>csv.writer</c> do Python.</summary>
  private static void AppendCsvRow(StringBuilder sb, params string[] fields)
  {
    for (var i = 0; i < fields.Length; i++)
    {
      if (i > 0)
        sb.Append(',');
      sb.Append(EscapeCsv(fields[i]));
    }
    sb.Append("\r\n");
  }

  private static string EscapeCsv(string value)
  {
    if (value.IndexOfAny([',', '"', '\n', '\r']) < 0)
      return value;
    return $"\"{value.Replace("\"", "\"\"")}\"";
  }
}
