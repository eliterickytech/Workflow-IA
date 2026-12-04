using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Guards;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>PostToolUse:Write|Edit|MultiEdit — delega a regra pura SecretScanRule.</summary>
public sealed class SecretScanHook(IMessageTemplates templates) : IHook
{
  public string Name => "secret_scan";

  public HookDecision Execute(HookPayload payload)
    => SecretScanRule.Evaluate(
      payload.FilePath ?? string.Empty,
      payload.EditedText ?? string.Empty,
      templates.Load(Name, "warn-findings"));
}
