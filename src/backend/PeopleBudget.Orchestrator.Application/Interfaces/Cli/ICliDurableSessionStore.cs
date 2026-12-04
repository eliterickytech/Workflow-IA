using PeopleBudget.Orchestrator.Application.Models.Cli;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Cli;

/// <summary>Compare-and-swap impede dois executores de iniciarem o mesmo turno.</summary>
public interface ICliDurableSessionStore
{
  Task<CliDurableSession?> GetAsync(Guid id, CancellationToken ct);
  Task<bool> SaveAsync(CliDurableSession session, long expectedRevision, CancellationToken ct);
}
