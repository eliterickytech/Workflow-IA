using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;

namespace PeopleBudget.Orchestrator.Application.Models.CatalogSync;

/// <summary>Resultado da classificacao/aplicacao de um item.</summary>
public sealed record CatalogSyncItemResult(string Family, string Key, ECatalogDriftKind Kind, string Action);

/// <summary>Resultado de uma execucao do sincronizador.</summary>
public sealed record CatalogSyncRunResult(
  Guid RunId,
  ECatalogSyncMode Mode,
  bool RepoAvailable,
  IReadOnlyList<CatalogSyncItemResult> Items,
  IReadOnlyDictionary<string, int> Counts);

/// <summary>Resumo cacheado de uma familia (para o GET /status barato).</summary>
public sealed record CatalogFamilyStatus(string Family, string AggregateHash, int TotalCount, int DriftCount);

/// <summary>Status geral do sincronizador.</summary>
public sealed record CatalogSyncStatus(
  bool RepoAvailable,
  DateTime? LastScannedAt,
  IReadOnlyList<CatalogFamilyStatus> Families,
  DateTime? LastSynchronizedAt = null);
