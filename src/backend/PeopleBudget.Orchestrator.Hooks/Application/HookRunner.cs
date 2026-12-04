using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.Application;

/// <summary>
/// Caso de uso transversal: executa um hook com telemetria. Hook que lanca
/// excecao NUNCA bloqueia o agente - vira Allow + telemetria de erro.
/// </summary>
public sealed class HookRunner(ITelemetrySink telemetry)
{
  public HookDecision Run(IHook hook, HookPayload payload)
  {
    var started = DateTimeOffset.UtcNow;
    HookDecision decision;
    try
    {
      decision = hook.Execute(payload);
    }
    catch (Exception ex)
    {
      telemetry.Record(hook.Name, "warn", output: null, error: $"hook crashed: {ex.Message}",
        startedAt: started, sessionId: payload.SessionId);
      return HookDecision.Allow();
    }

    var status = decision.Action switch
    {
      EHookAction.Block => "block",
      EHookAction.Warn => "warn",
      EHookAction.Allow when !string.IsNullOrWhiteSpace(decision.Message) => "warn",
      EHookAction.Context => "ok",
      _ => "ok",
    };
    var output = decision.Action == EHookAction.Context ? null : decision.Message;
    telemetry.Record(hook.Name, status, output: output, error: null,
      startedAt: started, sessionId: payload.SessionId);
    return decision;
  }
}
