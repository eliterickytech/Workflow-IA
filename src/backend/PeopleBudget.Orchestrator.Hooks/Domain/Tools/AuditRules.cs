using System.Globalization;
using System.Text.Json.Nodes;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Tools;

/// <summary>Resumo denormalizado da execucao linkada a uma activity (contadores + campos de coincidencia).</summary>
public sealed record ExecSummary(
  string? Id,
  string? Status,
  string? StartedAt,
  string? CompletedAt,
  int StepRuns,
  int PlannedSteps,
  int Actions);

/// <summary>
/// Achado de auditoria de UMA activity: identificacao, lista ordenada de codigos
/// (A-E) e, quando ha execucao linkada valida, o resumo dela.
/// </summary>
public sealed class AuditResult
{
  public required string Id { get; init; }
  public required string Code { get; init; }
  public List<string> Findings { get; } = new();
  public ExecSummary? Exec { get; set; }
}

/// <summary>
/// Regras puras da auditoria de activities (porta de <c>audit_activities.py</c>):
/// interpretam dados ja carregados (JsonObject de activity/execution) e devolvem
/// codigos de achado. Sem IO/HTTP — a coleta fica na Application. Cinco grupos:
/// A (cadastro basico), B (subprojetos), C (execucao linkada — codigo emitido na
/// Application conforme o HTTP), D (linha do tempo) e E (coincidencia/denormalizacao).
/// </summary>
public static class AuditRules
{
  /// <summary>Tolerancia (segundos) para considerar dois timestamps coincidentes.</summary>
  public const int DatetimeToleranceSeconds = 1;

  /// <summary>Campos de cadastro basico obrigatorios (grupo A).</summary>
  private static readonly string[] RequiredActivityFields = ["code", "title", "projectId", "workflowId"];

  /// <summary>Legenda dos codigos de achado (paridade com <c>CODE_DESC</c> do .py), em ordem de exibicao.</summary>
  public static readonly IReadOnlyList<KeyValuePair<string, string>> CodeDescriptions =
  [
    new("A:missing-code", "campo code vazio"),
    new("A:missing-title", "campo title vazio"),
    new("A:missing-projectId", "projectId vazio"),
    new("A:missing-workflowId", "workflowId vazio"),
    new("B:no-subprojects", "nenhum subProject declarado"),
    new("C:exec-not-found", "lastExecutionId aponta pra execucao inexistente (404)"),
    new("D:empty-timeline", "execucao sem stepRuns E sem plannedSteps"),
    new("D:no-stepruns-but-active", "execucao Running/Completed sem stepRuns registrados"),
    new("E:status-mismatch", "activity.lastExecutionStatus != execution.status"),
    new("E:startedAt-mismatch", "activity.lastExecutionStartedAt != execution.startedAt"),
    new("E:completedAt-mismatch", "activity.lastExecutionCompletedAt != execution.completedAt"),
  ];

  /// <summary>
  /// Grupos A (cadastro basico) e B (subprojetos): puros, dependem so da activity.
  /// Retorna os codigos na mesma ordem do .py (A por campo, depois B).
  /// </summary>
  public static List<string> CheckActivityBasics(JsonObject activity)
  {
    var findings = new List<string>();

    foreach (var key in RequiredActivityFields)
    {
      if (string.IsNullOrEmpty(Scalar(activity[key])))
        findings.Add($"A:missing-{key}");
    }

    if (activity["subProjectIds"] is not JsonArray subs || subs.Count == 0)
      findings.Add("B:no-subprojects");

    return findings;
  }

  /// <summary>
  /// Grupos D (linha do tempo) e E (coincidencia activity &lt;-&gt; execution):
  /// puros, recebem a execution ja carregada. Retorna os codigos na ordem do .py.
  /// </summary>
  public static List<string> CheckExecutionTimelineAndDenorm(JsonObject activity, JsonObject execData)
  {
    var findings = new List<string>();

    var stepRuns = (execData["stepRuns"] as JsonArray)?.Count ?? 0;
    var planned = (execData["plannedSteps"] as JsonArray)?.Count ?? 0;
    var execStatus = Scalar(execData["status"]);

    if (stepRuns == 0 && planned == 0)
      findings.Add("D:empty-timeline");
    else if (stepRuns == 0 && execStatus is "Completed" or "Running")
      findings.Add("D:no-stepruns-but-active");

    if (Scalar(activity["lastExecutionStatus"]) != execStatus)
      findings.Add("E:status-mismatch");
    if (!DatetimesMatch(Scalar(activity["lastExecutionStartedAt"]), Scalar(execData["startedAt"])))
      findings.Add("E:startedAt-mismatch");
    if (!DatetimesMatch(Scalar(activity["lastExecutionCompletedAt"]), Scalar(execData["completedAt"])))
      findings.Add("E:completedAt-mismatch");

    return findings;
  }

  /// <summary>Extrai o resumo denormalizado (contadores + campos) da execution linkada.</summary>
  public static ExecSummary Summarize(JsonObject execData) => new(
    Scalar(execData["id"]),
    Scalar(execData["status"]),
    Scalar(execData["startedAt"]),
    Scalar(execData["completedAt"]),
    (execData["stepRuns"] as JsonArray)?.Count ?? 0,
    (execData["plannedSteps"] as JsonArray)?.Count ?? 0,
    (execData["actions"] as JsonArray)?.Count ?? 0);

  /// <summary>Ha algum achado do grupo E (denormalizacao) que justifique o resync.</summary>
  public static bool HasDenormFinding(IEnumerable<string> findings)
    => findings.Any(f => f.StartsWith("E:", StringComparison.Ordinal));

  /// <summary>
  /// Dois timestamps ISO coincidem dentro da tolerancia. Ambos vazios = coincidem;
  /// so um vazio = divergem (paridade com <c>datetimes_match</c> do .py).
  /// </summary>
  public static bool DatetimesMatch(string? a, string? b, int toleranceSeconds = DatetimeToleranceSeconds)
  {
    var da = ParseIso(a);
    var db = ParseIso(b);
    if (da is null && db is null)
      return true;
    if (da is null || db is null)
      return false;
    return Math.Abs((da.Value - db.Value).TotalSeconds) <= toleranceSeconds;
  }

  /// <summary>Le um valor escalar (string/numero/bool) de um node JSON como string invariante, ou null.</summary>
  public static string? Scalar(JsonNode? node)
  {
    if (node is not JsonValue v)
      return null;
    if (v.TryGetValue<string>(out var s))
      return s;
    if (v.TryGetValue<double>(out var d))
      return d == Math.Floor(d) && !double.IsInfinity(d)
        ? ((long)d).ToString(CultureInfo.InvariantCulture)
        : d.ToString(CultureInfo.InvariantCulture);
    if (v.TryGetValue<bool>(out var b))
      return b ? "true" : "false";
    return v.ToJsonString().Trim('"');
  }

  private static DateTimeOffset? ParseIso(string? s)
  {
    if (string.IsNullOrEmpty(s))
      return null;
    return DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt)
      ? dt
      : null;
  }
}
