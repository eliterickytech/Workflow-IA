using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Estado operacional do sincronizador (RIC-63/RIC-176): um documento por escopo
/// (userId, projectId) na colecao catalog_sync_state. Guarda o lock single-flight
/// do escopo e o status cacheado por familia (para o GET /status ser barato).
/// NAO e um agregado de dominio - e plumbing.
/// </summary>
public sealed class CatalogSyncStateDocument
{
  public Guid Id { get; set; } = Guid.NewGuid();
  public Guid UserId { get; set; }
  public Guid ProjectId { get; set; }
  public SyncLockDocument? Lock { get; set; }
  public DateTime? LastSyncAt { get; set; }
  public List<CatalogFamilyStatusDocument> Families { get; set; } = new();
}

/// <summary>Lock single-flight do escopo (expira por TTL).</summary>
public sealed class SyncLockDocument
{
  public string Holder { get; set; } = default!;
  public DateTime AcquiredAt { get; set; }
  public DateTime ExpiresAt { get; set; }
}

/// <summary>
/// Resumo cacheado de uma familia para o status barato. Referencia a definicao por
/// FK (catalog_families._id), nunca por nome - renomear nao quebra o vinculo. O
/// aggregateHash e a impressao digital da familia (hash do conjunto key:file:db),
/// mantida como diagnostico: derivada do scan, custa zero extra.
/// </summary>
public sealed class CatalogFamilyStatusDocument
{
  public Guid Id { get; set; } = Guid.NewGuid();
  public Guid FamilyId { get; set; }
  public string AggregateHash { get; set; } = default!;
  public int TotalCount { get; set; }
  public int DriftCount { get; set; }
  public DateTime LastScannedAt { get; set; }
}

/// <summary>
/// Registro historico de uma execucao (colecao catalog_sync_runs), com escopo.
/// Gravado NO INICIO com FinishedAt nulo e fechado ao terminar: uma execucao
/// interrompida fica visivel como FinishedAt == null (diagnostico, nao silencio).
/// </summary>
public sealed class CatalogSyncRunDocument
{
  public Guid Id { get; set; }
  public Guid UserId { get; set; }
  public Guid ProjectId { get; set; }
  public ECatalogSyncMode Mode { get; set; }
  public DateTime StartedAt { get; set; }
  public DateTime? FinishedAt { get; set; }
  public Guid ExecutedBy { get; set; }
  public List<CatalogRunItemDocument> Items { get; set; } = new();
}

/// <summary>Item classificado dentro de um run (familia referenciada por FK).</summary>
public sealed class CatalogRunItemDocument
{
  public Guid Id { get; set; } = Guid.NewGuid();
  public Guid FamilyId { get; set; }
  public string ItemKey { get; set; } = default!;
  public ECatalogDriftKind Kind { get; set; }

  /// <summary>Acao: import | export | pending-removal | pruned | skipped | none.</summary>
  public string Action { get; set; } = "none";
}
