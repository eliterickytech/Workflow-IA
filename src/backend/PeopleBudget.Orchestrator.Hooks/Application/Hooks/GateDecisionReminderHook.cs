using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>
/// Stop — lembra gate AwaitingApproval pendente no portal (RIC-53 / H4).
/// Dedupe (HOOKS-3): 1x por gate (por step corrente).
/// </summary>
public sealed class GateDecisionReminderHook(
  IExecutionState state, IOrchestratorApi api, IMessageTemplates templates) : IHook
{

  public string Name => "gate_decision_reminder";

  public HookDecision Execute(HookPayload payload)
  {
    if (!state.HasActiveExecution) return HookDecision.Allow();

    var execId = state.ExecutionId;
    if (execId is null) return HookDecision.Allow();

    var snapshot = api.GetExecution(execId);
    if (snapshot is null) return HookDecision.Allow();

    if (!string.Equals(snapshot.Status, "awaitingapproval", StringComparison.OrdinalIgnoreCase))
      return HookDecision.Allow();

    var key = $"gate:{state.CurrentStepOrder}";
    if (state.GetFlag("gateRemindedFor") == key) return HookDecision.Allow();
    state.SetFlag("gateRemindedFor", key);

    var target = snapshot.ActivityId ?? execId;
    return HookDecision.Context(TemplateText.Substitute(
      templates.Load(Name, "context-gate-pending"),
      ("ISSUE", state.ActiveIssue ?? "?"), ("TARGET", target)),
      eventName: "Stop");
  }
}
