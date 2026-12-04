using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>
/// Concilia o Portal com o Jira: cadastra a atividade que falta, com data de inicio e de fim
/// historicas, e conclui a execucao que segue aberta no Portal quando a issue ja esta fechada no Jira.
/// Os endpoints de criacao e de execucao ja aceitam as datas (<c>startedAt</c> ao abrir a execucao,
/// <c>endedAt</c> ao concluir); o que faltava era quem as calculasse. Sem <c>--apply</c> so lista o que
/// faria (dry-run).
///
/// <para>Datas, na ordem: inicio = primeiro comentario do <c>--author</c> (ou o primeiro de todos)
/// e fim = comentario de expedicao (ou o ultimo comentario); sem comentarios, o periodo da sprint
/// ("Sprint 25: 02/03 a 06/03/2026"). Sem nenhum dos dois a issue fica de fora, nunca com a data de
/// hoje.</para>
///
/// <para>Workflow: artefatos de SDD na pasta (<c>00-</c> a <c>06-*.md</c> ou <c>*-sdd.md</c>) indicam
/// "SDD - Fullstack"; qualquer outra coisa e Harness, o workflow de quem conduz pela sessao.</para>
///
/// <para>Uso: <c>backfill_activities --issues arquivo.txt --project-id GUID [--out dir] [--author Nome]
/// [--apply]</c>, uma ISSUE por linha. Exit: 0 ok, 1 alguma issue falhou, 2 uso/token.</para>
/// </summary>
public sealed class BackfillActivitiesTool(IUserSessionReader sessions, IApiClient api, IProjectPaths paths) : ITool
{
  private const string HarnessWorkflow = "Harness";
  private const string SddWorkflow = "SDD - Fullstack";
  private const decimal DefaultEstimate = 1m;
  private static readonly string[] ClosedStatuses = ["Concluído", "Closed", "Done", "Teste de Aceitação Concluído"];
  private static readonly string[] TerminalExecutions = ["Completed", "Failed", "Cancelled", "Rejected"];
  private static readonly TimeSpan LocalOffset = TimeSpan.FromHours(-3);
  private static readonly Regex SprintPeriod = new(@"(\d{2})/(\d{2})\s*a\s*(\d{2})/(\d{2})/(\d{4})", RegexOptions.Compiled);
  private static readonly Regex SddArtifact = new(@"^(0[0-6]-.+\.md|.+-sdd\.(md|html))$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

  public string Name => "backfill_activities";

  public int Run(IReadOnlyList<string> argv)
  {
    var args = new ArgList(argv);
    var issuesFile = args.Get("issues");
    var inlineKeys = args.Get("keys");
    var projectId = args.Get("project-id");
    var hasIssues = !string.IsNullOrWhiteSpace(inlineKeys) || (!string.IsNullOrWhiteSpace(issuesFile) && File.Exists(issuesFile));
    if (!hasIssues || !Guid.TryParse(projectId, out _))
    {
      Console.Error.WriteLine("  [ERRO] uso: backfill_activities (--issues <arquivo.txt> | --keys A-1,B-2) --project-id <guid> [--since yyyy-MM-dd] [--out <dir>] [--author <nome>] [--apply]");
      return ToolExit.Usage;
    }
    if (!TrackingSupport.HasUsableSession(sessions))
    {
      Console.Error.WriteLine(TrackingSupport.NoTokenMessage);
      return ToolExit.Usage;
    }

    var apply = args.Flag("apply");
    var author = args.GetOr("author", string.Empty);
    var outDir = args.Get("out") ?? Path.Combine(paths.Root, "data", paths.Slug, "out");
    var workflows = LoadWorkflowIds();
    if (workflows is null || !workflows.ContainsKey(HarnessWorkflow))
    {
      Console.Error.WriteLine("  [ERRO] nao consegui listar os workflows na API.");
      return ToolExit.Fail;
    }

    var since = DateTimeOffset.TryParse(args.Get("since"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var sinceAt) ? sinceAt : (DateTimeOffset?)null;
    var keys = (string.IsNullOrWhiteSpace(inlineKeys) ? File.ReadAllLines(issuesFile!) : inlineKeys.Split(','))
      .Select(l => l.Trim().ToUpperInvariant())
      .Where(l => l.Length > 0)
      .Distinct()
      .ToList();

    Console.WriteLine($"  {(apply ? "APPLY" : "DRY-RUN")}: {keys.Count} issues");
    Console.WriteLine($"  {Pad("issue", 18)} {Pad("workflow", 16)} {Pad("inicio", 17)} {Pad("fim", 17)} {Pad("jira", 14)} acao");
    var failures = 0;
    foreach (var key in keys)
    {
      var plan = Plan(key, author, outDir);
      if (plan.Skip is { } reason)
      {
        Console.WriteLine($"  {Pad(key, 18)} PULADA: {reason}");
        failures++;
        continue;
      }
      if (since is { } limit && plan.Start < limit)
      {
        Console.WriteLine($"  {Pad(key, 18)} FORA DO PERIODO: inicio {Fmt(plan.Start)} anterior a {limit:dd/MM/yyyy}");
        continue;
      }
      var existing = FindActivity(key);
      var action = DecideAction(plan, existing);
      Console.WriteLine($"  {Pad(key, 18)} {Pad(plan.Workflow, 16)} {Pad(Fmt(plan.Start), 17)} {Pad(Fmt(plan.End), 17)} {Pad(plan.JiraStatus, 14)} {action}");
      if (apply && action != "nada a fazer" && !Execute(plan, existing, workflows[plan.Workflow], projectId!))
        failures++;
    }

    Console.WriteLine(failures == 0 ? "  [OK] concluido." : $"  [WARN] {failures} issue(s) com problema.");
    return failures == 0 ? ToolExit.Ok : ToolExit.Fail;
  }

  private Dictionary<string, string>? LoadWorkflowIds()
  {
    var resp = api.Send("GET", "/api/workflows");
    if (!resp.Ok || resp.Node() is not JsonArray list)
      return null;
    var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    foreach (var node in list)
      if (node is JsonObject w && Str(w, "name") is { } name && Str(w, "id") is { } id)
        map[name] = id;
    return map;
  }

  private BackfillPlan Plan(string key, string author, string outDir)
  {
    var resp = api.Send("GET", $"/api/jira/issue/{key}");
    if (!resp.Ok || resp.Json() is not { } issue)
      return BackfillPlan.Skipped(key, $"Jira indisponivel ({Reason(resp)})");

    var (start, end, source) = ResolveDates(issue, author);
    if (start is null || end is null)
      return BackfillPlan.Skipped(key, "sem comentarios nem periodo de sprint para datar");

    decimal estimate = DefaultEstimate;
    if (issue["storyPoints"] is JsonValue sp && sp.TryGetValue<decimal>(out var points) && points > 0)
      estimate = points;

    var summary = Str(issue, "summary");
    return new BackfillPlan(
      key,
      string.IsNullOrWhiteSpace(summary) ? key : summary,
      Str(issue, "description") ?? string.Empty,
      Str(issue, "sprint") ?? string.Empty,
      estimate,
      InferWorkflow(key, outDir),
      start.Value,
      end.Value,
      source,
      Str(issue, "status") ?? string.Empty,
      null);
  }

  private static (DateTimeOffset? Start, DateTimeOffset? End, string Source) ResolveDates(JsonObject issue, string author)
  {
    var comments = (issue["comments"] as JsonArray ?? new JsonArray())
      .OfType<JsonObject>()
      .Select(c => (Author: Str(c, "author") ?? string.Empty, At: ParseJira(Str(c, "created")), Body: Str(c, "body") ?? string.Empty))
      .Where(c => c.At is not null)
      .Select(c => (c.Author, At: c.At!.Value, c.Body))
      .OrderBy(c => c.At)
      .ToList();

    if (comments.Count > 0)
    {
      var mine = author.Length == 0
        ? comments
        : comments.Where(c => c.Author.Contains(author, StringComparison.OrdinalIgnoreCase)).ToList();
      var start = (mine.Count > 0 ? mine : comments)[0].At;
      var dispatch = comments.LastOrDefault(c => c.Body.Contains("Expedi", StringComparison.OrdinalIgnoreCase));
      var end = dispatch.At != default ? dispatch.At : comments[^1].At;
      if (end < start) end = start;
      return (start, end, dispatch.At != default ? "comentarios (expedicao)" : "comentarios");
    }

    var match = SprintPeriod.Match(Str(issue, "sprint") ?? string.Empty);
    if (match.Success)
    {
      var year = int.Parse(match.Groups[5].Value, CultureInfo.InvariantCulture);
      var from = new DateTimeOffset(year, Int(match, 2), Int(match, 1), 9, 0, 0, LocalOffset);
      var to = new DateTimeOffset(year, Int(match, 4), Int(match, 3), 18, 0, 0, LocalOffset);
      return (from, to, "sprint");
    }
    return (null, null, string.Empty);
  }

  private static string InferWorkflow(string key, string outDir)
  {
    var folder = Directory.Exists(Path.Combine(outDir, key))
      ? Path.Combine(outDir, key)
      : Directory.EnumerateDirectories(outDir, "sprint*")
        .Select(s => Path.Combine(s, key))
        .FirstOrDefault(Directory.Exists);
    if (folder is null)
      return HarnessWorkflow;
    return Directory.EnumerateFiles(folder).Any(f => SddArtifact.IsMatch(Path.GetFileName(f)))
      ? SddWorkflow
      : HarnessWorkflow;
  }

  private JsonObject? FindActivity(string key)
  {
    var resp = api.Send("GET", $"/api/activities?search={Uri.EscapeDataString(key)}&pageSize=50");
    var items = (resp.Json()?["items"] as JsonArray) ?? (resp.Json()?["data"] as JsonArray);
    return items?.OfType<JsonObject>().FirstOrDefault(a => string.Equals(Str(a, "code"), key, StringComparison.OrdinalIgnoreCase));
  }

  private static bool IsClosed(BackfillPlan plan) => ClosedStatuses.Contains(plan.JiraStatus, StringComparer.OrdinalIgnoreCase);

  private static string DecideAction(BackfillPlan plan, JsonObject? existing)
  {
    var closed = IsClosed(plan);
    if (existing is null)
      return closed ? "cadastrar e concluir" : "cadastrar (sem execucao: issue aberta/cancelada no Jira)";
    var executionStatus = Str(existing, "lastExecutionStatus");
    if (executionStatus is null)
      return closed ? "abrir execucao e concluir" : "nada a fazer";
    if (TerminalExecutions.Contains(executionStatus))
      return "nada a fazer";
    return closed ? $"concluir execucao aberta ({executionStatus})" : "nada a fazer";
  }

  private bool Execute(BackfillPlan plan, JsonObject? existing, string workflowId, string projectId)
  {
    var activityId = existing is null ? CreateActivity(plan, workflowId, projectId) : Str(existing, "id");
    if (activityId is null)
      return false;
    if (!IsClosed(plan))
      return true;

    var executionId = existing is not null && Str(existing, "lastExecutionStatus") is { } status && !TerminalExecutions.Contains(status)
      ? Str(existing, "lastExecutionId")
      : OpenExecution(activityId, plan.Start);
    if (executionId is null)
      return false;

    var started = existing is not null && ParseJira(Str(existing, "lastExecutionStartedAt")) is { } at ? at : plan.Start;
    var ended = plan.End < started ? started : plan.End;
    var done = api.Send("PUT", $"/api/executions/{executionId}/complete", new JsonObject
    {
      ["endedAt"] = ended.ToString("o", CultureInfo.InvariantCulture),
      ["durationSeconds"] = (long)(ended - started).TotalSeconds,
      ["finalVerdict"] = "Issue fechada no Jira; execucao concluida na conciliacao com o Portal.",
    });
    if (!done.Ok)
      Console.WriteLine($"    [WARN] execucao nao concluida: {Reason(done)}");
    return done.Ok;
  }

  private string? CreateActivity(BackfillPlan plan, string workflowId, string projectId)
  {
    var created = api.Send("POST", "/api/activities", new JsonObject
    {
      ["code"] = plan.Key,
      ["title"] = plan.Title,
      ["description"] = plan.Description,
      ["sprint"] = plan.Sprint,
      ["workflowId"] = workflowId,
      ["projectId"] = projectId,
      ["estimate"] = plan.Estimate,
    });
    if (created.Ok && Str(created.Json(), "id") is { } id)
      return id;
    Console.WriteLine($"    [WARN] atividade nao criada: {Reason(created)}");
    return null;
  }

  private string? OpenExecution(string activityId, DateTimeOffset startedAt)
  {
    var started = api.Send("POST", "/api/executions", new JsonObject
    {
      ["activityId"] = activityId,
      ["startedAt"] = startedAt.ToString("o", CultureInfo.InvariantCulture),
    });
    if (started.Ok && (Str(started.Json(), "id") ?? Str(started.Json(), "executionId")) is { } id)
      return id;
    Console.WriteLine($"    [WARN] execucao nao aberta: {Reason(started)}");
    return null;
  }

  private static DateTimeOffset? ParseJira(string? raw)
  {
    if (string.IsNullOrWhiteSpace(raw)) return null;
    return DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var at)
      || DateTimeOffset.TryParseExact(raw, "yyyy-MM-dd'T'HH:mm:ss.fffzzz", CultureInfo.InvariantCulture, DateTimeStyles.None, out at)
      ? at
      : null;
  }

  private static int Int(Match match, int group) => int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);

  private static string? Str(JsonObject? node, string name)
    => node?[name] is JsonValue v && v.TryGetValue<string>(out var s) ? s : node?[name]?.ToString();

  private static string Reason(ApiResponse resp)
    => resp.Json() is { } body && Str(body, "message") is { } message ? message : $"status={resp.Status} {resp.Error}";

  private static string Fmt(DateTimeOffset at) => at.ToOffset(LocalOffset).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

  private static string Pad(string text, int width) => text.Length >= width ? text : text.PadRight(width);

  private sealed record BackfillPlan(
    string Key,
    string Title,
    string Description,
    string Sprint,
    decimal Estimate,
    string Workflow,
    DateTimeOffset Start,
    DateTimeOffset End,
    string Source,
    string JiraStatus,
    string? Skip)
  {
    public static BackfillPlan Skipped(string key, string reason)
      => new(key, key, string.Empty, string.Empty, DefaultEstimate, HarnessWorkflow, default, default, string.Empty, string.Empty, reason);
  }
}
