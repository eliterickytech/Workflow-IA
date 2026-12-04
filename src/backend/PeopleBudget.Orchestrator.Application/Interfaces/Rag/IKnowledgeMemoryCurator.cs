using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

/// <summary>
/// Human curation of distilled memories (RIC-48): approve promotes the document as
/// human-validated knowledge; discard soft-deletes it so retrieval ignores it.
/// </summary>
public interface IRagMemoryCurator
{
  /// <summary>
  /// Returns true when the informed collection alias is curatable
  /// (execution_memories, solution_patterns or playbooks, with or without the rag_ prefix).
  /// </summary>
  /// <param name="collection">Collection alias informed by the caller.</param>
  bool IsSupportedCollection(string collection);

  /// <summary>
  /// Marks the memory document as human-approved.
  /// </summary>
  /// <param name="collection">Curatable collection alias.</param>
  /// <param name="id">Document identifier.</param>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>True when the document was found and updated.</returns>
  Task<bool> ApproveAsync(string collection, Guid id, CancellationToken ct = default);

  /// <summary>
  /// Soft-deletes the memory document (discarded=true). Retrieval ignores discarded documents.
  /// </summary>
  /// <param name="collection">Curatable collection alias.</param>
  /// <param name="id">Document identifier.</param>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>True when the document was found and updated.</returns>
  Task<bool> DiscardAsync(string collection, Guid id, CancellationToken ct = default);

  /// <summary>
  /// Undoes a discard (discarded=false), bringing the document back to retrieval.
  /// </summary>
  /// <param name="collection">Curatable collection alias.</param>
  /// <param name="id">Document identifier.</param>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>True when the document was found and updated.</returns>
  Task<bool> RestoreAsync(string collection, Guid id, CancellationToken ct = default);
}
