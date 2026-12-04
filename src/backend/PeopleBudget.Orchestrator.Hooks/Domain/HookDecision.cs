namespace PeopleBudget.Orchestrator.Hooks.Domain;

public enum EHookAction
{
  /// <summary>Segue o fluxo, sem mensagem.</summary>
  Allow = 0,
  /// <summary>Segue o fluxo, mas avisa (stderr).</summary>
  Warn = 1,
  /// <summary>Bloqueia a tool call (PreToolUse) / re-engaja (Stop).</summary>
  Block = 2,
  /// <summary>Injeta contexto no proximo turno do agente (additionalContext,
  /// stdout JSON).</summary>
  Context = 3,
}

/// <summary>
/// Decisao de um guard — value object PURO do dominio (sem exit code, sem IO;
/// o mapeamento para o protocolo do CLI e responsabilidade da Infrastructure).
/// </summary>
public readonly record struct HookDecision(EHookAction Action, string? Message = null, string? EventName = null)
{
  public static HookDecision Allow() => new(EHookAction.Allow);
  public static HookDecision Warn(string message) => new(EHookAction.Warn, message);
  public static HookDecision Block(string message) => new(EHookAction.Block, message);

  /// <summary>Contexto para o proximo turno. eventName deve casar o evento real
  /// do hook (Stop, SessionStart, SubagentStop, SessionEnd, UserPromptSubmit) —
  /// null usa o hook_event_name do payload.</summary>
  public static HookDecision Context(string message, string? eventName = null)
    => new(EHookAction.Context, message, eventName);
}
