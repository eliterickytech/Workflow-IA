using PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

/// <summary>Configuracao de sistema por projeto (`project_settings`). Leitura
/// pelo projeto e escrita por secao (parcial), para nao sobrescrever secoes que
/// nao estao sendo editadas.</summary>
public interface IProjectSettingsRepository
{
  Task<ProjectSettings?> GetByProjectAsync(Guid projectId, CancellationToken ct = default);
  Task UpsertEstimationAsync(Guid projectId, EstimationRule estimation, CancellationToken ct = default);
  Task UpsertRoiAsync(Guid projectId, RoiSettings roi, CancellationToken ct = default);
  Task UpsertProductDatabasesAsync(
    Guid projectId, IReadOnlyList<ProductDatabaseEnvironment> environments, CancellationToken ct = default);
}
