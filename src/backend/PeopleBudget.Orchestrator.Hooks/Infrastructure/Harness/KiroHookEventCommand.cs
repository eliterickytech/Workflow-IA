using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Protocol;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Harness;

/// <summary>Adapta o evento nativo do Kiro ao mesmo plano de guards dos demais harnesses.</summary>
public static class KiroHookEventCommand
{
  public static int Run(string eventName, HookPayload payload, bool portalLaunched,
    Func<HookPayload, HookDecision> dispatch, TextWriter output, TextWriter error)
  {
    if (!HookEventPlan.IsEvent(eventName))
    {
      error.WriteLine("Evento Kiro desconhecido. Confira os hooks gerados pela Sincronizacao do Ambiente.");
      return 1;
    }
    if (portalLaunched) return 0;
    if (string.IsNullOrWhiteSpace(payload.SessionId))
    {
      error.WriteLine("Evento Kiro sem session_id original. Nao use uma sessao default nem execute a atividade; confira a sincronizacao e abra uma nova conversa.");
      return 1;
    }

    var nativePayload = payload with { HookEventName = eventName };
    return Emit(dispatch(nativePayload), nativePayload, output, error);
  }

  /// <summary>O Kiro injeta stdout textual; PreToolUse usa exit 2 e Stop V3 usa a decisao JSON.</summary>
  public static int Emit(HookDecision decision, HookPayload payload, TextWriter output, TextWriter error)
  {
    if (decision.Action == EHookAction.Block)
    {
      if (HookProtocol.IsTurnEnd(payload))
      {
        output.WriteLine(HookProtocol.TurnEndBlock(decision.Message ?? string.Empty).ToJsonString());
        return 0;
      }
      error.WriteLine(decision.Message);
      return HookProtocol.ExitBlock;
    }
    if (!string.IsNullOrWhiteSpace(decision.Message)) output.WriteLine(decision.Message);
    return 0;
  }
}
