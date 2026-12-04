using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.Application;

/// <summary>
/// Caso de uso de um hook: recebe o payload do evento e devolve a decisao do
/// dominio. O nome e o MESMO do .py original (a telemetria/painel agrega na
/// mesma serie) e e o subcomando do exe (ma-hooks.dll &lt;name&gt;).
/// </summary>
public interface IHook
{
  string Name { get; }
  HookDecision Execute(HookPayload payload);
}
