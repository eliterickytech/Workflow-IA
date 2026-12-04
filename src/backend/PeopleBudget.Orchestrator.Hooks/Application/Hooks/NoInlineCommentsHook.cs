using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Guards;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>PreToolUse:Write|Edit|MultiEdit — bloqueia comentario inline em codigo
/// C#. Delega a regra pura NoInlineCommentRule.</summary>
public sealed class NoInlineCommentsHook(IMessageTemplates templates) : IHook
{
  public string Name => "no_inline_comments";

  public HookDecision Execute(HookPayload payload)
    => NoInlineCommentRule.Evaluate(
      payload.FilePath ?? string.Empty,
      payload.EditedText ?? string.Empty,
      templates.Load(Name, "block-inline-comment"));
}
