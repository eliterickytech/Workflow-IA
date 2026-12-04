using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

/// <summary>
/// Reorders a candidate pool by relevance to the query, in a single model call.
///
/// <para>The hybrid search is tuned for recall: it brings the right document into the pool but
/// does not reliably put it first, because lexical and vector scores measure similarity, not
/// whether the passage answers the question. The reranker reads the query and the candidates
/// together and decides the order — which is the judgement the scores cannot make.</para>
///
/// <para><b>Listwise on purpose.</b> Scoring each candidate on its own would cost one call per
/// document; for a pool of thirty that is thirty sequential round trips on every search. One
/// call that sees the whole list also lets the model compare candidates against each other,
/// which is what ranking actually is.</para>
/// </summary>
public interface IRagReranker
{
  /// <summary>
  /// Reorders candidates by relevance and keeps the best ones.
  /// </summary>
  /// <param name="query">The user query the candidates should answer.</param>
  /// <param name="candidates">Candidate pool, in retrieval order.</param>
  /// <param name="topN">How many candidates to keep.</param>
  /// <param name="userIdOrEmail">Owner of the AI connection used for the call.</param>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>
  /// The reordered candidates, at most <paramref name="topN"/>. Returns the original order
  /// (truncated) when no connection is configured or the model answer cannot be trusted:
  /// reranking is an improvement over the retrieval order, never a precondition for it.
  /// </returns>
  Task<IReadOnlyList<KnowledgeSearchResult>> RerankAsync(
    string query,
    IReadOnlyList<KnowledgeSearchResult> candidates,
    int topN,
    string? userIdOrEmail = null,
    CancellationToken ct = default);
}
