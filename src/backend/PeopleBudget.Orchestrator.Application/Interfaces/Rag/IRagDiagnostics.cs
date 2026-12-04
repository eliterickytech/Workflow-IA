using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

public interface IRagDiagnostics
{
  Task<KnowledgeEmbeddingsAuditResult> AuditEmbeddingsAsync(CancellationToken ct = default);

  /// <summary>
  /// Repairs RAG documents persisted without a usable embedding: scans every rag_*
  /// collection that carries embeddings for documents flagged with needsEmbedding or
  /// whose embedding is missing/with an unexpected dimension, regenerates the embedding
  /// and clears the flag.
  /// </summary>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>Per-collection summary of repaired and failed documents.</returns>
  Task<KnowledgeEmbeddingRepairResult> RepairEmbeddingsAsync(CancellationToken ct = default);

  Task<KnowledgeRetrievalProbeResult> ProbeRetrievalAsync(
    string query,
    IReadOnlyCollection<string>? projects = null,
    int topK = 5,
    CancellationToken ct = default);
}
