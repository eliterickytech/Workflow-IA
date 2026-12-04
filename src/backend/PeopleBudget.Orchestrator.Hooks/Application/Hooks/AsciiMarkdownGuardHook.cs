using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Guards;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>PostToolUse:Write|Edit|MultiEdit — delega a regra pura AsciiMarkdownRule.</summary>
public sealed class AsciiMarkdownGuardHook(IMessageTemplates templates) : IHook
{
  public string Name => "ascii_markdown_guard";

  public HookDecision Execute(HookPayload payload)
    => AsciiMarkdownRule.Evaluate(
      payload.FilePath ?? string.Empty,
      payload.EditedText ?? string.Empty,
      templates.Load(Name, "warn-diacritics"));
}
