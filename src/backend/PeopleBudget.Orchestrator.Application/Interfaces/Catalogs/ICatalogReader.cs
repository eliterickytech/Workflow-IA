using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Catalogs;

/// <summary>
/// Reader read-only para as collections de catalogo (`execution_statuses`)
/// seedadas via migration. Application define o contrato; Infrastructure
/// implementa direto via IMongoDatabase (sem aggregate).
/// </summary>
public interface ICatalogReader
{
  Task<IReadOnlyList<CatalogItemDto>> ListExecutionStatusesAsync(CancellationToken ct = default);
}
