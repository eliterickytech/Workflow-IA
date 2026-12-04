using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Guards;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>PreToolUse:Bash — resolve a ISSUE e o AGENTE ativos (portas) e delega a regra
/// pura, que decide tanto o nome quanto o direito de criar a branch.</summary>
public sealed class BranchNameGuardHook(IExecutionState state, IMessageTemplates templates) : IHook
{
  public string Name => "branch_name_guard";

  public HookDecision Execute(HookPayload payload)
  {
    var issue = state.ActiveIssue;
    if (string.IsNullOrWhiteSpace(issue)) return HookDecision.Allow();
    return BranchNameRule.Evaluate(
      payload.Command ?? string.Empty,
      issue,
      templates.Load(Name, "block"),
      state.ActiveAgent,
      templates.Load(Name, "role-block"));
  }
}
