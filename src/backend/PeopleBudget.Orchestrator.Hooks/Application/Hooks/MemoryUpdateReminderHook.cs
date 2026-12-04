using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>
/// Stop — lembra de persistir memoria/licoes da ISSUE via skill 'update-project-memory'.
/// SOFT (nao bloqueia). HOOKS-3: no maximo 1x por step.
/// </summary>
public sealed class MemoryUpdateReminderHook(
  IExecutionState state, IWorkspace workspace, IMessageTemplates templates) : IHook
{

  public string Name => "memory_update_reminder";

  public HookDecision Execute(HookPayload payload)
  {
    if (!state.HasActiveExecution) return HookDecision.Allow();

    var issue = state.ActiveIssue;
    if (string.IsNullOrWhiteSpace(issue)) return HookDecision.Allow();

    var step = state.CurrentStepOrder ?? string.Empty;
    if (state.GetFlag("memoryRemindedForStep") == step)
      return HookDecision.Allow();
    state.SetFlag("memoryRemindedForStep", step);

    var issueSlug = issue.ToLowerInvariant().Replace("/", "-").Replace(" ", "-");

    return HookDecision.Context(TemplateText.Substitute(
      templates.Load(Name, "context-memory"),
      ("ISSUE", issue), ("ISSUE_SLUG", issueSlug), ("OUT_DIR", $"data/{workspace.Slug}/out")),
      eventName: "Stop");
  }
}
