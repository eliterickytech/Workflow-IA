using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Guards;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>PreToolUse:Bash — delega a regra pura PushRule (RIC-53 / H3).</summary>
public sealed class PushGuardHook(IMessageTemplates templates) : IHook
{
  public string Name => "push_guard";

  public HookDecision Execute(HookPayload payload)
    => PushRule.Evaluate(
      payload.Command ?? string.Empty,
      templates.Load(Name, "block-force"),
      templates.Load(Name, "block-protected"),
      templates.Load(Name, "warn-inline-description"));
}
