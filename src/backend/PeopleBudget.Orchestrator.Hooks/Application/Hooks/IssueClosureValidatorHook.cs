using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>
/// Stop — checklist de 5 criterios obrigatorios antes de fechar a ISSUE.
/// Dispara com execucao ativa proxima do fechamento (currentStepOrder >= 5 OU
/// readyToClose=true). Criterios: cadastrada no portal; >=1 subprojeto;
/// relatorio executivo (Jira preferido, fallback local); licoes aprendidas;
/// memoria da ISSUE. SOFT (avisa, nao bloqueia). HOOKS-3: nao repete o
/// checklist se nada mudou desde o ultimo Stop (hash).
/// </summary>
public sealed class IssueClosureValidatorHook(
  IExecutionState state, IOrchestratorApi api, IWorkspace workspace, IJiraGateway jira,
  IMessageTemplates templates) : IHook
{

  private static readonly HashSet<string> PortalHealthyStatus = new(StringComparer.Ordinal)
  { "Completed", "AwaitingApproval", "Running", "AwaitingClosure" };

  private static readonly string[] ExecutiveMarkers =
  [
    "[RELATORIO-EXECUTIVO]", "[RELATÓRIO-EXECUTIVO]", "[EXECUTIVE-REPORT]",
    "## Relatorio Executivo", "## Relatório Executivo", "## Executive Report",
  ];

  public string Name => "issue_closure_validator";

  public HookDecision Execute(HookPayload payload)
  {
    if (!state.HasActiveExecution) return HookDecision.Allow();
    var issue = state.ActiveIssue;
    var execId = state.ExecutionId;
    if (issue is null || execId is null) return HookDecision.Allow();
    if (!ShouldRun()) return HookDecision.Allow();

    var snapshot = api.GetExecution(execId);

    var portal = CheckPortal(snapshot);
    var subs = CheckSubProjects(snapshot);
    var report = CheckExecutiveReport(issue);
    var lessons = CheckLessonsLearned(issue);
    var memory = CheckMemory(issue);

    var checks = new List<(string Check, bool Ok, string Detail)>
    {
      ("Cadastrada no portal", portal.Ok, portal.Detail),
      ("Subprojetos associados", subs.Ok, subs.Detail),
      ("Relatorio executivo", report.Ok, report.Detail),
      ("Licoes aprendidas", lessons.Ok, lessons.Detail),
      ("Memoria", memory.Ok, memory.Detail),
    };

    var lines = new List<string>
    {
      TemplateText.Substitute(
        templates.Load(Name, "header"), ("ISSUE", issue)),
    };
    var pending = 0;
    foreach (var (check, ok, detail) in checks)
    {
      lines.Add($"  {(ok ? "[OK]  " : "[FAIL]")} {check}: {detail}");
      if (!ok) pending++;
    }

    lines.Add(string.Empty);
    lines.Add(pending == 0
      ? templates.Load(Name, "footer-ok")
      : TemplateText.Substitute(
          templates.Load(Name, "footer-pending"),
          ("PENDING_COUNT", pending.ToString())));

    var result = string.Join("\n", lines);
    var resultHash = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(result)))[..12].ToLowerInvariant();

    if (state.GetFlag("closureCheckHash") == resultHash)
    {
      if (pending == 0) return HookDecision.Allow();
      return HookDecision.Warn(TemplateText.Substitute(
        templates.Load(Name, "warn-unchanged"),
        ("ISSUE", issue), ("PENDING_COUNT", pending.ToString())));
    }
    state.SetFlag("closureCheckHash", resultHash);
    return HookDecision.Warn(result);
  }

  private bool ShouldRun()
  {
    if (state.ReadyToClose) return true;
    return double.TryParse(state.CurrentStepOrder, NumberStyles.Any, CultureInfo.InvariantCulture, out var step)
      && step >= 5;
  }

  private static (bool Ok, string Detail) CheckPortal(ExecutionSnapshot? snapshot)
  {
    if (snapshot is null) return (false, "API offline ou token invalido (refaca o login no Portal)");
    var status = snapshot.Status ?? "?";
    if (!PortalHealthyStatus.Contains(status))
      return (false, $"status='{status}' nao indica execucao cadastrada");
    return (true, $"status={status}");
  }

  private static (bool Ok, string Detail) CheckSubProjects(ExecutionSnapshot? snapshot)
  {
    if (snapshot is null) return (false, "nao foi possivel consultar API");
    if (snapshot.SubProjectCount == 0) return (false, "0 subprojetos associados");
    return (true, $"{snapshot.SubProjectCount} subprojeto(s)");
  }

  private (bool Ok, string Detail) CheckExecutiveReport(string issue)
  {
    if (jira.HasCredentials)
    {
      var data = jira.GetIssue(issue);
      if (data is not null)
      {
        var (ok, detail) = JiraHasExecutiveReport(data);
        if (ok) return (true, detail);

        var localPresent =
          workspace.FileExists(OutPath(issue, "executive-report.md"))
          || workspace.FileExists(OutPath(issue, $"{issue}-executive-report.md"));
        return localPresent
          ? (false, "arquivo local existe mas NAO publicado no JIRA — " + detail)
          : (false, "ausente no JIRA — " + detail);
      }
    }

    string[] candidates =
    [
      OutPath(issue, "executive-report.md"),
      OutPath(issue, $"{issue}-executive-report.md"),
      Path.Combine(workspace.ProjectRoot, "data", "out", $"{issue}-executive-report.md"),
    ];
    foreach (var c in candidates)
    {
      if (workspace.FileExists(c) && workspace.FileSize(c) > 500)
      {
        var suffix = jira.HasCredentials
          ? " (API JIRA indisponivel — verificado local)"
          : " (validacao JIRA pulada — sem sessao do harness para consultar o orquestrador)";
        return (true, Rel(c) + suffix);
      }
    }
    return (false, "executive-report.md ausente local E nao publicado no JIRA");
  }

  private static (bool Ok, string Detail) JiraHasExecutiveReport(JiraIssueSnapshot data)
  {
    static bool HasMarkerAndSize(string? text)
      => text is { Length: >= 500 }
        && ExecutiveMarkers.Any(m => text.Contains(m, StringComparison.OrdinalIgnoreCase));

    if (HasMarkerAndSize(data.Description)) return (true, "publicado no JIRA (description)");
    for (var i = 0; i < data.Comments.Count; i++)
    {
      if (HasMarkerAndSize(data.Comments[i].Body))
        return (true, $"publicado no JIRA (comentario #{i + 1} por {data.Comments[i].Author})");
    }
    return (false, "nenhum comentario/description com marcador + 500 chars");
  }

  private (bool Ok, string Detail) CheckLessonsLearned(string issue)
  {
    string[] candidates =
    [
      OutPath(issue, $"{issue}-lessons-learned.md"),
      OutPath(issue, "lessons-learned.md"),
      Path.Combine(workspace.ProjectRoot, "data", "out", $"{issue}-lessons-learned.md"),
    ];
    foreach (var c in candidates)
    {
      if (workspace.FileExists(c) && workspace.FileSize(c) > 300)
        return (true, Rel(c));
    }
    return (false, "lessons-learned.md ausente ou muito curto");
  }

  private (bool Ok, string Detail) CheckMemory(string issue)
  {
    var memDir = workspace.FindMemoryDir();
    if (memDir is null) return (false, "memory dir do harness nao encontrado");
    var slug = issue.ToLowerInvariant().Replace("/", "-");
    var f = Path.Combine(memDir, $"{slug}.md");
    if (workspace.FileExists(f) && workspace.FileSize(f) > 200)
      return (true, $"memory/{slug}.md");
    return (false, $"memory/{slug}.md ausente ou muito curto");
  }

  private string OutPath(string issue, string file)
    => Path.Combine(workspace.ProjectRoot, "data", "out", issue, file);

  private string Rel(string absolute)
    => Path.GetRelativePath(workspace.ProjectRoot, absolute).Replace('\\', '/');
}
