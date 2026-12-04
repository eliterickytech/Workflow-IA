using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Persistencia operacional do sincronizador (RIC-63/RIC-176): lock single-flight,
/// status cacheado e historico de runs, tudo por escopo (userId, projectId).
/// Colecoes catalog_sync_state (um doc por escopo) e catalog_sync_runs.
/// </summary>
public interface ICatalogSyncStore
{
  /// <summary>Adquire o lock do escopo atomicamente (respeitando TTL de locks
  /// expirados). Retorna false se outro detentor ativo ja o possui.</summary>
  Task<bool> TryAcquireLockAsync(CatalogSyncScope scope, string holder, TimeSpan ttl, CancellationToken ct = default);

  /// <summary>Libera o lock do escopo somente se o detentor for o informado.</summary>
  Task ReleaseLockAsync(CatalogSyncScope scope, string holder, CancellationToken ct = default);

  /// <summary>Estado do escopo (ou um default vazio se ainda nao existe).</summary>
  Task<CatalogSyncStateDocument> GetStateAsync(CatalogSyncScope scope, CancellationToken ct = default);

  /// <summary>Mescla o status das familias varridas no doc do escopo (entradas de
  /// familias fora do run - ex.: run restrito por direcao - sao preservadas).</summary>
  Task SaveStatusAsync(CatalogSyncScope scope, IReadOnlyList<CatalogFamilyStatusDocument> families, DateTime scannedAt, CancellationToken ct = default);

  /// <summary>Insere o run ABERTO (FinishedAt nulo) no inicio da execucao.</summary>
  Task StartRunAsync(CatalogSyncRunDocument run, CancellationToken ct = default);

  /// <summary>Fecha o run: grava os itens e o FinishedAt.</summary>
  Task CompleteRunAsync(Guid runId, IReadOnlyList<CatalogRunItemDocument> items, DateTime finishedAt, CancellationToken ct = default);

  /// <summary>Runs mais recentes (ordenados por inicio desc).</summary>
  Task<IReadOnlyList<CatalogSyncRunDocument>> RecentRunsAsync(int limit, CancellationToken ct = default);

  Task<DateTime?> LastAppliedAtAsync(CatalogSyncScope scope, CancellationToken ct = default)
    => Task.FromResult<DateTime?>(null);
}
