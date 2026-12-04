using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Guards;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>PostToolUse:Write|Edit — delega a regra pura InlineIssueIdRule.</summary>
public sealed class NoInlineIssueIdHook(IMessageTemplates templates) : IHook
{
  public string Name => "no_inline_issue_id";

  public HookDecision Execute(HookPayload payload)
    => InlineIssueIdRule.Evaluate(
      payload.FilePath ?? string.Empty,
      payload.EditedText ?? string.Empty,
      templates.Load(Name, "warn-inline-issue"));
}
