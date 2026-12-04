using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
namespace PeopleBudget.Orchestrator.Application.Models.Rag;

public record KnowledgeEmbeddingsAuditResult(
  bool EmbeddingsAvailable,
  string? ConnectionSource,
  int DocumentCount,
  int DocumentEmbeddingCount,
  IReadOnlyList<KnowledgeEmbeddingCoverageItem> CoverageByCategory,
  IReadOnlyList<KnowledgeSearchIndexAuditItem> SearchIndexes,
  KnowledgeSearchEnvironmentAudit? Environment = null);

/// <summary>
/// Snapshot of the retrieval environment: MongoDB server version, availability of the
/// $rankFusion and $vectorSearch stages, per-collection embedding statistics and the
/// effective search path verdict (rankFusion | vectorOnly | regexFallback).
/// </summary>
/// <param name="MongoServerVersion">MongoDB server version reported by buildInfo.</param>
/// <param name="RankFusionAvailable">Whether a minimal $rankFusion aggregate succeeded.</param>
/// <param name="RankFusionError">Error captured when probing $rankFusion.</param>
/// <param name="VectorSearchAvailable">Whether a minimal $vectorSearch aggregate on the vector_index succeeded.</param>
/// <param name="VectorSearchError">Error captured when probing $vectorSearch.</param>
/// <param name="EffectiveSearchPath">The effective search path verdict.</param>
/// <param name="CollectionStats">Embedding statistics per rag_* collection.</param>
public record KnowledgeSearchEnvironmentAudit(
  string? MongoServerVersion,
  bool RankFusionAvailable,
  string? RankFusionError,
  bool VectorSearchAvailable,
  string? VectorSearchError,
  string EffectiveSearchPath,
  IReadOnlyList<KnowledgeCollectionEmbeddingStats> CollectionStats);

/// <summary>
/// Embedding statistics for a rag_* collection.
/// </summary>
/// <param name="CollectionName">Collection name.</param>
/// <param name="TotalDocuments">Total documents.</param>
/// <param name="EmbeddedDocuments">Documents with an embedding of the expected dimension.</param>
/// <param name="EmptyEmbeddingDocuments">Documents with a missing or empty embedding.</param>
/// <param name="WrongDimensionDocuments">Documents whose embedding has an unexpected dimension.</param>
/// <param name="NeedsEmbeddingDocuments">Documents flagged with needsEmbedding.</param>
public record KnowledgeCollectionEmbeddingStats(
  string CollectionName,
  long TotalDocuments,
  long EmbeddedDocuments,
  long EmptyEmbeddingDocuments,
  long WrongDimensionDocuments,
  long NeedsEmbeddingDocuments);

/// <summary>
/// Result of the embedding repair flow (rag-audit --repair).
/// </summary>
/// <param name="Collections">Per-collection repair summary.</param>
public record KnowledgeEmbeddingRepairResult(
  IReadOnlyList<KnowledgeEmbeddingRepairItem> Collections);

/// <summary>
/// Repair summary for one collection.
/// </summary>
/// <param name="CollectionName">Collection name.</param>
/// <param name="Candidates">Documents that matched the repair criteria.</param>
/// <param name="Repaired">Documents whose embedding was regenerated.</param>
/// <param name="Failed">Documents whose regeneration failed (flag kept).</param>
public record KnowledgeEmbeddingRepairItem(
  string CollectionName,
  int Candidates,
  int Repaired,
  int Failed);

public record KnowledgeEmbeddingCoverageItem(
  string Scope,
  int TotalItems,
  int EmbeddedItems);

public record KnowledgeSearchIndexAuditItem(
  string CollectionName,
  string IndexName,
  string IndexType,
  bool Exists,
  string? Status,
  bool Queryable,
  string? Error = null);

public record KnowledgeRetrievalProbeResult(
  string Query,
  IReadOnlyList<string> Projects,
  IReadOnlyList<KnowledgeSearchResult> Results);
