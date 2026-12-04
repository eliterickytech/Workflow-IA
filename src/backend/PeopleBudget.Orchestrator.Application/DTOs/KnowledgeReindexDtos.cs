namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>
/// Unified reindex request (RIC-45): dispatches to the code and/or documentation
/// reindex handlers according to the target.
/// </summary>
/// <param name="Target">"code", "docs" or "all".</param>
/// <param name="RepositorySlug">Optional repository slug filter (code target only).</param>
/// <param name="Force">Forces a full reindex, ignoring the incremental skips.</param>
public record UnifiedReindexRequest(
  string Target,
  string? RepositorySlug = null,
  bool Force = false);

/// <summary>
/// Unified reindex response: carries the result of each dispatched handler.
/// </summary>
/// <param name="Target">Requested target.</param>
/// <param name="Docs">Documentation reindex result, when the target included docs.</param>
public record UnifiedReindexResponse(
  string Target,
  ReindexDocumentKnowledgeResponse? Docs);
