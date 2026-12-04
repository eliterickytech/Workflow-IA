using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Guards;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>PreToolUse:Write|Edit|MultiEdit — delega a regra pura SkillMirrorRule.</summary>
public sealed class SkillMirrorGuardHook(IMessageTemplates templates) : IHook
{
  public string Name => "skill_mirror_guard";

  public HookDecision Execute(HookPayload payload)
    => SkillMirrorRule.Evaluate(
      payload.FilePath ?? string.Empty,
      templates.Load(Name, "block-mirror-write"));
}
