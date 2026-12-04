namespace PeopleBudget.Orchestrator.Domain.Interfaces.Services;

public interface IOrchestratorDatabaseReadService
{
  Task<IReadOnlyList<string>> ListCollectionsAsync(CancellationToken ct = default);

  Task<OrchestratorDatabaseFindResult> FindAsync(
    string collection,
    string? filterJson = null,
    string? projectionJson = null,
    int? limit = null,
    CancellationToken ct = default);

  Task<long> CountAsync(
    string collection,
    string? filterJson = null,
    CancellationToken ct = default);
}

public sealed record OrchestratorDatabaseFindResult(
  string Collection,
  IReadOnlyList<string> Documents);
