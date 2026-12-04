using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Guards;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>PreToolUse:Bash — delega a regra pura CommitNoVerifyRule.</summary>
public sealed class CommitNoVerifyEnforcerHook(IMessageTemplates templates) : IHook
{
  public string Name => "commit_no_verify_enforcer";

  public HookDecision Execute(HookPayload payload)
    => CommitNoVerifyRule.Evaluate(
      payload.Command ?? string.Empty,
      templates.Load(Name, "block"));
}
