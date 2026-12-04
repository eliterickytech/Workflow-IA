using PeopleBudget.Orchestrator.Application.Models.Execution;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Execution;

public interface IActivityContextResolver
{
  /// <param name="ownerUserId">
  /// Dono da execucao. O contexto e lido do tracker configurado DESSE usuario — nunca de uma
  /// credencial compartilhada, que faria a acao de todos sair no nome de uma pessoa (RIC-133).
  /// </param>
  Task<string> ResolveAsync(
    string activity,
    string? requestedContext,
    string? ownerUserId = null,
    CancellationToken ct = default);
}
