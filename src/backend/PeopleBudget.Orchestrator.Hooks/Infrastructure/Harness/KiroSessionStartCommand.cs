using PeopleBudget.Orchestrator.Hooks.Application;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Harness;

/// <summary>Adaptador SessionStart do Kiro: stdout textual e identidade do evento, sem sessao sintetica.</summary>
public static class KiroSessionStartCommand
{
  public static int Run(HookPayload payload, Func<IHook> sessionContext, bool portalLaunched,
    TextWriter output, TextWriter error)
  {
    if (portalLaunched) return 0;
    if (string.IsNullOrWhiteSpace(payload.SessionId))
    {
      error.WriteLine("Kiro SessionStart sem session_id. Nao execute harness on/off, session_context ou a atividade sem o ID original. Confira o hook sincronizado e abra uma nova conversa.");
      return 1;
    }

    var decision = sessionContext().Execute(payload with { HookEventName = "SessionStart" });
    if (!string.IsNullOrWhiteSpace(decision.Message)) output.WriteLine(decision.Message);
    return 0;
  }
}
