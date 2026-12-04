using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>
/// SessionStart — sincroniza o estado local da atividade com o portal (RIC-53 / H2): injeta o
/// status real, detecta ZUMBI (portal Completed com estado local vivo) e EXPIRA o estado
/// abandonado. Fallback silencioso se a API estiver offline.
///
/// <para>Ate a RIC-282 o hook tambem rodava no Stop, comparando o step aberto a mao
/// (<c>track_activity start-step</c>) com o do portal. O registro manual de steps saiu: step so
/// existe na execucao do MAF, que o grava ela mesma, e nao ha mais step local para divergir.</para>
///
/// <para><b>Abandono agora expira, nao so reclama.</b> Ate 07/09/2026 o hook apenas avisava
/// "sem update ha N horas" e seguia tratando a execucao como ativa. Uma execucao aberta em
/// 30/08, sem um step sequer, continuou bloqueando os guardrails por OITO DIAS enquanto o
/// aviso aparecia em toda sessao — texto que ninguem le duas vezes. Aviso que se repete sem
/// consequencia vira ruido; passado o limite, o estado sai.</para>
///
/// <para>A janela de aviso existe para o caso legitimo: trabalho retomado no dia seguinte.
/// Alem do limite de expiracao, a chance de ser retomada e menor que a de estar esquecida —
/// e o custo de errar e baixo, porque reabrir a atividade custa um comando.</para>
/// </summary>
public sealed class ExecutionStateSyncHook(
  IExecutionState state,
  IOrchestratorApi api,
  IMessageTemplates templates,
  IActiveExecutionWriter activeExecution) : IHook
{
  private static readonly HashSet<string> DoneStates = new(StringComparer.OrdinalIgnoreCase)
  { "completed", "cancelled", "canceled", "failed", "rejected" };

  /// <summary>A partir daqui o estado local so avisa: pode ser trabalho retomado amanha.</summary>
  private const int AbandonWarningHours = 24;

  /// <summary>A partir daqui o estado local EXPIRA. Tres dias sem um unico update nao e
  /// pausa, e esquecimento — e um guardrail preso a ele bloqueia trabalho legitimo.</summary>
  private const int AbandonExpiryHours = 72;

  public string Name => "execution_state_sync";

  public HookDecision Execute(HookPayload payload)
  {
    if (!state.HasActiveExecution) return HookDecision.Allow();

    var issue = state.ActiveIssue;
    var execId = state.ExecutionId;
    if (execId is null) return HookDecision.Allow();

    var snapshot = api.GetExecution(execId);

    var lines = new List<string>();
    if (snapshot is null)
    {
      lines.Add("  - Portal offline/sem token: usando so o estado local.");
    }
    else
    {
      var status = snapshot.Status ?? "?";
      lines.Add($"  - Portal: status={status}, step={snapshot.CurrentStepOrder}");
      if (DoneStates.Contains(status))
      {
        activeExecution.Clear();
        lines.Add(TemplateText.Substitute(
          templates.Load(Name, "line-zombie-cleared"),
          ("STATUS", status)));
      }
    }
    var age = state.FileAgeHours;
    if (age is > AbandonExpiryHours)
    {
      activeExecution.Clear();
      lines.Add(TemplateText.Substitute(
        templates.Load(Name, "line-abandoned-expired"),
        ("AGE_HOURS", $"{age:F0}"), ("LIMIT_HOURS", $"{AbandonExpiryHours}")));
    }
    else if (age is > AbandonWarningHours)
    {
      lines.Add(TemplateText.Substitute(
        templates.Load(Name, "line-abandoned"),
        ("AGE_HOURS", $"{age:F0}")));
    }

    return HookDecision.Context(TemplateText.Substitute(
      templates.Load(Name, "context-sync"),
      ("ISSUE", issue ?? "?"), ("DETAILS", string.Join("\n", lines))),
      eventName: "SessionStart");
  }
}
