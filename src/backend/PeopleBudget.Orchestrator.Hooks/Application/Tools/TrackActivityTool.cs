using System.Globalization;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Services;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>
/// Ciclo de vida de uma atividade na API + espelho local (porta do
/// <c>track_activity.py</c>). Subcomandos: start-harness, start-activity, end-activity,
/// request-approval, wait-decision. Emite
/// <c>TRACKING_EXECUTION_ID</c>/<c>GATE_ID</c>. Exit lifecycle: 0 API+local ok,
/// 1 API falhou (espelho salvo, workflow segue), 2 uso/config. Exit do polling de
/// gate: 0 approved, 1 rejected, 2 outro verdict, 3 timeout, 4 cancelled, 9 erro.
/// Nao existe subcomando <c>fail-activity</c> (falha = <c>end-activity --status
/// failed</c>).
///
/// <para>Mantem DOIS estados, com papeis distintos (RIC-237): o espelho por ISSUE em
/// <c>data/{slug}/out/{ISSUE}/tracking.json</c>, que sobrevive a queda da API, e o estado da
/// execucao ATIVA em <c>~/.peoplebudget/active-execution.json</c>, que e o que os guardrails
/// consultam. Ate a RIC-237 so o primeiro era escrito, e por isso <c>HasActiveExecution</c>
/// nunca era verdadeiro para hook nenhum.</para>
///
/// <para>Nao ha registro de step aqui. Ate a RIC-282 existiam start-step, end-step e retry, em
/// que o proprio modelo informava em que step estava, seguindo uma skill. Workflow executa no
/// MAF, que grava cada step na execucao; um caminho paralelo so dava duas verdades.</para>
///
/// <para>Gate de cobertura (DRHOPERACAO-941): <c>end-activity --status completed</c> recusa com
/// exit <see cref="ExitCoverageRefused"/> e a instrucao do <see cref="IDeliveryCoverage"/> quando ha
/// tarefa do tecnico.md sem implementacao ou falta o parecer do CodeReviewer. Toda CLI encerra
/// por este comando, entao o gate vale mesmo onde o fim de turno nao bloqueia. O override e
/// explicito e auditavel: <c>--force-close --reason "..."</c> grava o motivo no veredito final da
/// execucao, no espelho local e na telemetria do hook.</para>
///
/// <para>Com os PRs verificados, o veredito final da execucao leva o resumo da entrega: o link de
/// cada PR e o comentario no tracker (<see cref="DeliveryCoverageVerdict.DeliverySummary"/>).</para>
///
/// <para>Antes de concluir, o <c>end-activity</c> envia o consumo acumulado de cada sessao do
/// harness (<see cref="IUsageFlusher"/>): o Stop do ultimo turno chegaria com a execucao ja
/// terminada e seria recusado, e o turno sumiria da conta.</para>
/// </summary>
public sealed class TrackActivityTool(
  IApiClient api,
  ILocalMirror mirror,
  IClock clock,
  IActiveExecutionWriter activeExecution,
  IDeliveryCoverage? coverage = null,
  ITelemetrySink? telemetry = null,
  IMessageTemplates? templates = null,
  IUsageFlusher? usage = null) : ITool
{
  /// <summary>end-activity recusado pelo gate de cobertura.</summary>
  public const int ExitCoverageRefused = 5;

  /// <summary>Tamanho minimo do motivo do --force-close.</summary>
  public const int MinForceReasonChars = 15;

  public string Name => "track_activity";

  public int Run(IReadOnlyList<string> argv)
  {
    var args = new ArgList(argv);
    return args.Command switch
    {
      "start-harness" => StartHarness(args),
      "start-activity" => StartActivity(args),
      "end-activity" => EndActivity(args),
      "request-approval" => RequestApproval(args),
      "wait-decision" => WaitDecision(args),
      _ => Usage($"[ERRO] subcomando invalido: '{args.Command}'. Use start-harness|start-activity|end-activity|"
        + "request-approval|wait-decision. Steps nao se registram a mao: o MAF grava cada um na execucao."),
    };
  }

  /// <summary>Campos que so o encerramento escreve. Uma nova passagem pela MESMA issue os
  /// herdava do espelho anterior, produzindo estado quimera: <c>status=pending</c> convivendo
  /// com <c>ended_at</c> e <c>final_verdict</c> da passagem passada — chegou a gravar um
  /// <c>ended_at</c> QUATRO MINUTOS ANTES do <c>started_at</c>.</summary>
  private static readonly string[] ClosureFields =
    ["ended_at", "final_verdict", "duration_seconds"];

  /// <summary>
  /// A sessao do harness assume a ISSUE: a API le a issue no Jira, cadastra a atividade no projeto
  /// ativo com o workflow Harness (ou passa a existente para ele) e abre a execucao conduzida pela
  /// CLI, ja em andamento. Daqui em diante a sessao trabalha na ISSUE; encerrar e o
  /// <c>end-activity</c> de sempre.
  /// </summary>
  private int StartHarness(ArgList args)
  {
    var issue = (args.Get("issue") ?? string.Empty).Trim().ToUpperInvariant();
    if (issue.Length == 0)
      return Usage("  [ERRO] --issue obrigatorio (ex.: DRHOPERACAO-123).");

    var resp = api.Send("POST", "/api/harness/activities", new JsonObject { ["issueKey"] = issue }, timeoutSeconds: 150);
    if (!resp.Ok || resp.Json() is not { } body)
    {
      var message = resp.Json() is { } error ? S(error, "message") : null;
      Console.WriteLine($"  [ERRO] a API nao assumiu a {issue}: {message ?? Reason(resp)}");
      return ToolExit.Fail;
    }

    var activityId = S(body, "activityId") ?? string.Empty;
    var executionId = S(body, "executionId");
    var key = S(body, "issueKey") ?? issue;
    if (executionId is null)
    {
      Console.WriteLine("  [ERRO] a API respondeu sem a execucao.");
      return ToolExit.Fail;
    }

    var startedAt = NowIso();
    var state = mirror.Load(key);
    state["issue"] = key;
    state["activity_id"] = activityId;
    state["execution_id"] = executionId;
    state["workflow"] = "harness";
    state["started_at"] = startedAt;
    state["status"] = "running";
    foreach (var residuo in ClosureFields) state.Remove(residuo);
    mirror.Save(key, state);
    activeExecution.Write(new ActiveExecutionSnapshot(key, activityId, executionId, startedAt));

    var origem = S(body, "created") == "true" ? "cadastrada agora"
      : S(body, "workflowChanged") == "true" ? "ja existia; workflow trocado para Harness"
      : "ja existia";
    Console.WriteLine($"  [OK] {key} assumida pela sessao do harness ({origem}).");
    Console.WriteLine($"  Titulo: {S(body, "title")}");
    Console.WriteLine($"  Tipo: {S(body, "issueType") ?? "-"} | Status no Jira: {S(body, "status") ?? "-"} | Anexos: {S(body, "attachments") ?? "0"}");
    if (S(body, "url") is { } url)
      Console.WriteLine($"  Link: {url}");
    if (S(body, "executionReused") == "true")
      Console.WriteLine("  Execucao do harness que ja estava aberta foi retomada.");
    Console.WriteLine($"HARNESS_ACTIVITY_ID={activityId}");
    Console.WriteLine($"TRACKING_EXECUTION_ID={executionId}");
    return ToolExit.Ok;
  }

  private int StartActivity(ArgList args)
  {
    var activityId = (args.Get("activity-id") ?? string.Empty).Trim();
    if (activityId.Length == 0)
      return Usage("  [ERRO] --activity-id obrigatorio (Guid da Activity ja cadastrada).");

    var startedAt = NowIso();
    var payload = new JsonObject { ["activityId"] = activityId, ["startedAt"] = startedAt };
    var resp = api.Send("POST", "/api/executions", payload);

    string? executionId = null;
    if (resp.Ok && resp.Json() is { } body)
      executionId = S(body, "id") ?? S(body, "executionId");
    else
      Console.WriteLine($"  [WARN] API nao respondeu: {Reason(resp)}. Persistindo localmente.");

    var issue = (args.Get("issue") ?? string.Empty).Trim();
    if (issue.Length == 0) issue = activityId;

    var state = mirror.Load(issue);
    state["issue"] = issue;
    state["activity_id"] = activityId;
    state["execution_id"] = executionId;
    state["started_at"] = startedAt;
    state["status"] = "pending";
    foreach (var residuo in ClosureFields) state.Remove(residuo);
    mirror.Save(issue, state);

    if (executionId is not null)
    {
      activeExecution.Write(new ActiveExecutionSnapshot(issue, activityId, executionId, startedAt));
      Console.WriteLine($"  [OK] atividade iniciada. executionId={executionId}");
      Console.WriteLine($"TRACKING_EXECUTION_ID={executionId}");
      return ToolExit.Ok;
    }
    Console.WriteLine("  [WARN] atividade nao registrada na API. Espelho local salvo.");
    Console.WriteLine("  [WARN] estado de execucao ativa NAO gravado: sem execucao no portal,");
    Console.WriteLine("         destravar os guardrails seria mentir para eles.");
    return ToolExit.Fail;
  }

  /// <summary>
  /// Encerra a execucao. O estado da execucao ativa e limpo ANTES da chamada de API e
  /// independentemente do resultado dela: aquele arquivo existe para AUTORIZAR trabalho, e a
  /// autorizacao acaba quando o operador declara o fim. Registrar o encerramento no portal e
  /// outro assunto — se a API recusar, o certo e o guardrail voltar a fechar, nunca continuar
  /// aberto por causa de uma requisicao que falhou.
  /// </summary>
  private int EndActivity(ArgList args)
  {
    if (RequireIssueState(args, out var issue, out var state) is { } bad) return bad;
    var status = args.Get("status");
    if (status is not ("completed" or "failed" or "cancelled"))
      return Usage("  [ERRO] --status obrigatorio (completed|failed|cancelled).");

    var finalVerdict = args.Get("final-verdict") ?? string.Empty;
    var forced = false;
    if (status == "completed" && CoverageGate(args, issue, state, ref finalVerdict, ref forced) is { } refused)
      return refused;

    var endedAt = NowIso();
    state["ended_at"] = endedAt;
    state["status"] = status;
    state["final_verdict"] = finalVerdict;
    var duration = DurationSeconds(S(state, "started_at"), endedAt);
    if (duration is { } d) state["duration_seconds"] = d;
    mirror.Save(issue, state);

    var execId = S(state, "execution_id");
    if (execId is null)
    {
      Console.WriteLine("  [WARN] sem execution_id. Apenas espelho local atualizado.");
      return ToolExit.Fail;
    }

    var isCompleted = status == "completed";
    var path = isCompleted
      ? $"/api/executions/{execId}/complete"
      : $"/api/executions/{execId}/fail";
    FlushUsage(execId);

    var payload = new JsonObject
    {
      ["endedAt"] = endedAt,
      ["durationSeconds"] = Num(duration),
      ["finalVerdict"] = finalVerdict,
    };
    if (!isCompleted)
      payload["reason"] = finalVerdict.Length > 0 ? finalVerdict : "workflow encerrado com falha";
    else if (forced)
      payload["forceClose"] = true;

    activeExecution.Clear();

    var resp = api.Send("PUT", path, payload);
    if (resp.Ok)
    {
      mirror.Delete(issue);
      Console.WriteLine($"  [OK] atividade encerrada (status={status})");
      return ToolExit.Ok;
    }
    Console.WriteLine($"  [WARN] API nao registrou end: {Reason(resp)}. Espelho local salvo.");
    return ToolExit.Fail;
  }

  /// <summary>
  /// Envia o acumulado das sessoes com a execucao ainda aberta. Falha aqui so avisa: o
  /// encerramento segue, porque perder o consumo de um turno e menos grave que deixar a atividade
  /// aberta.
  /// </summary>
  private void FlushUsage(string executionId)
  {
    if (usage is null) return;
    var result = usage.Flush(executionId);
    if (result.Sessions == 0)
    {
      Console.WriteLine("  [WARN] consumo: nenhuma sessao do harness registrada nesta execucao.");
      return;
    }

    var notMeasured = result.NotMeasured > 0 ? $", {result.NotMeasured} nao medida(s)" : string.Empty;
    Console.WriteLine(result.Sent == result.Sessions
      ? $"  [OK] consumo enviado: {result.Sessions} sessao(oes), {result.Tokens.ToString("N0", CultureInfo.InvariantCulture)} tokens{notMeasured}."
      : $"  [WARN] consumo enviado de {result.Sent} de {result.Sessions} sessao(oes) ({result.Tokens.ToString("N0", CultureInfo.InvariantCulture)} tokens{notMeasured}).");
  }

  /// <summary>
  /// Aplica o gate de cobertura antes de concluir. Devolve o exit code quando recusa; null quando
  /// o encerramento pode seguir (sem pendencia, ou override aceito, ja registrado no veredito).
  /// </summary>
  private int? CoverageGate(ArgList args, string mirrorKey, JsonObject state, ref string finalVerdict, ref bool forced)
  {
    if (coverage is null) return null;
    var issue = S(state, "issue") ?? mirrorKey;
    var startedAt = DateTimeOffset.TryParse(S(state, "started_at"), CultureInfo.InvariantCulture,
      DateTimeStyles.AssumeUniversal, out var at) ? at : (DateTimeOffset?)null;
    var verdict = coverage.Evaluate(issue, startedAt, S(state, "execution_id"));
    if (verdict.DeliverySummary.Length > 0 && !finalVerdict.Contains(verdict.DeliverySummary, StringComparison.Ordinal))
      finalVerdict = finalVerdict.Length > 0 ? $"{finalVerdict} | {verdict.DeliverySummary}" : verdict.DeliverySummary;
    if (!verdict.Blocks) return null;

    if (!args.Has("force-close"))
    {
      Console.WriteLine(verdict.Message);
      Console.WriteLine();
      if (templates is not null)
        Console.WriteLine(TemplateText.Substitute(
          templates.Load("delivery_coverage_gate", "end-activity-refused"), ("ISSUE", issue)));
      return ExitCoverageRefused;
    }

    var reason = (args.Get("reason") ?? string.Empty).Trim();
    if (reason.Length < MinForceReasonChars)
      return Usage($"  [ERRO] --force-close exige --reason \"...\" com pelo menos {MinForceReasonChars} caracteres: o motivo fica registrado na execucao.");

    var started = clock.UtcNow;
    var audit = $"[FORCE-CLOSE] {reason} | gate: {verdict.Status} | pendencias: {verdict.PendingSummary}";
    finalVerdict = finalVerdict.Length > 0 ? $"{finalVerdict} | {audit}" : audit;
    state["coverage_override"] = new JsonObject
    {
      ["reason"] = reason,
      ["status"] = verdict.Status.ToString(),
      ["pending"] = verdict.PendingSummary,
      ["at"] = NowIso(),
    };
    telemetry?.Record("delivery_coverage_gate", "warn", output: $"force-close {issue}: {audit}", error: null,
      startedAt: started);
    Console.WriteLine($"  [WARN] gate de cobertura ignorado por --force-close. Motivo registrado: {reason}");
    forced = true;
    return null;
  }

  private int RequestApproval(ArgList args)
  {
    var issue = args.Get("issue");
    if (string.IsNullOrWhiteSpace(issue)) return GateError("  [ERRO] --issue obrigatorio.");
    var state = mirror.Load(issue);
    var execId = S(state, "execution_id");
    if (execId is null)
      return GateError("  [ERRO] sem execution_id no espelho local. Rode start-activity antes.");

    var gate = args.Get("gate");
    if (string.IsNullOrWhiteSpace(gate)) return GateError("  [ERRO] --gate obrigatorio.");

    var payload = new JsonObject { ["gateName"] = gate, ["details"] = NonEmpty(args.Get("details")) };
    var resp = api.Send("POST", $"/api/executions/{execId}/gates", payload);
    if (!resp.Ok || resp.Json() is not { } body)
      return GateError($"  [ERRO] falha ao criar gate: {Reason(resp)}");

    var gateId = S(body, "id");
    if (gateId is null) return GateError("  [ERRO] resposta sem gate id.");

    Console.WriteLine($"  [OK] gate criado (id={gateId}, name={gate}). Aguardando decisao no Portal...");
    Console.WriteLine($"GATE_ID={gateId}");

    return PollGate($"/api/executions/{execId}/gates/{gateId}",
      args.GetInt("timeout", 3600), args.GetDouble("poll-interval", 3.0));
  }

  private int WaitDecision(ArgList args)
  {
    var issue = args.Get("issue");
    if (string.IsNullOrWhiteSpace(issue)) return GateError("  [ERRO] --issue obrigatorio.");
    var state = mirror.Load(issue);
    var execId = S(state, "execution_id");
    if (execId is null) return GateError("  [ERRO] sem execution_id no espelho local.");

    var gateId = args.Get("gate-id");
    if (string.IsNullOrWhiteSpace(gateId)) return GateError("  [ERRO] --gate-id obrigatorio.");

    return PollGate($"/api/executions/{execId}/gates/{gateId}",
      args.GetInt("timeout", 3600), args.GetDouble("poll-interval", 3.0));
  }

  private int PollGate(string gatePath, int timeoutSeconds, double pollSeconds)
  {
    var deadline = clock.UtcNow.AddSeconds(Math.Max(1, timeoutSeconds));
    while (clock.UtcNow < deadline)
    {
      var resp = api.Send("GET", gatePath);
      if (resp.Ok && resp.Json() is { } body)
      {
        var gateStatus = (S(body, "status") ?? string.Empty).ToLowerInvariant();
        if (gateStatus == "decided")
        {
          var verdict = (S(body, "verdict") ?? string.Empty).Trim().ToLowerInvariant();
          var comment = S(body, "comment") ?? string.Empty;
          Console.WriteLine($"  [OK] gate decidido: verdict='{verdict}', comment='{comment}'");
          if (verdict is "approved" or "approve" or "yes" or "entregue") return 0;
          if (verdict is "rejected" or "reject" or "no" or "bloqueado") return 1;
          return 2;
        }
        if (gateStatus == "cancelled") { Console.WriteLine("  [WARN] gate cancelado."); return 4; }
        if (gateStatus == "timedout") { Console.WriteLine("  [WARN] gate em timeout."); return 3; }
      }
      else
      {
        Console.WriteLine($"  [WARN] poll falhou: {Reason(resp)}");
      }
      clock.Sleep(TimeSpan.FromSeconds(Math.Max(0.5, pollSeconds)));
    }
    Console.WriteLine($"  [WARN] timeout local apos {timeoutSeconds}s sem decisao.");
    return 3;
  }


  private int? RequireIssueState(ArgList args, out string issue, out JsonObject state)
  {
    issue = args.Get("issue") ?? string.Empty;
    state = new JsonObject();
    if (string.IsNullOrWhiteSpace(issue))
      return Usage("  [ERRO] --issue obrigatorio.");
    state = mirror.Load(issue);
    if (string.IsNullOrWhiteSpace(S(state, "issue")))
      return Usage("  [ERRO] atividade nao iniciada (start-activity primeiro).");
    return null;
  }

  private string NowIso() => clock.UtcNow.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture);

  private static int? DurationSeconds(string? startIso, string? endIso)
  {
    if (!DateTimeOffset.TryParse(startIso, out var s) || !DateTimeOffset.TryParse(endIso, out var e))
      return null;
    return (int)(e - s).TotalSeconds;
  }

  private static JsonNode? Num(int? value) => value is { } v ? JsonValue.Create(v) : null;

  private static string? NonEmpty(string? s)
    => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

  private static string Reason(ApiResponse resp)
    => resp.Error ?? resp.Status.ToString(CultureInfo.InvariantCulture);

  private static string? S(JsonObject o, string key)
    => o.TryGetPropertyValue(key, out var node) ? TrackingSupport.Scalar(node) : null;

  private static int Usage(string message)
  {
    Console.WriteLine(message);
    return ToolExit.Usage;
  }

  private static int GateError(string message)
  {
    Console.WriteLine(message);
    return 9;
  }
}
