using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Application.Models.Rag;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

public interface IRagVectorSearch
{
  Task<IReadOnlyList<RAGSearchResult>> SearchAsync(
    string query,
    int topK = 5,
    CancellationToken ct = default,
    string? userIdOrEmail = null);

  /// <summary>
  /// Searches the documentation lane. When <paramref name="projects"/> is informed,
  /// results are restricted to documents scoped to those projects, keeping global
  /// documents (empty project scope) included by convention.
  /// </summary>
  /// <param name="query">Free-text query.</param>
  /// <param name="documentType">Optional document type restriction.</param>
  /// <param name="topK">Maximum number of results.</param>
  /// <param name="ct">Cancellation token.</param>
  /// <param name="userIdOrEmail">User context used to resolve the embedding connection.</param>
  /// <param name="projects">Project slugs used to filter by project scope.</param>
  /// <returns>The ranked search results.</returns>
  Task<IReadOnlyList<RAGSearchResult>> SearchAsync(
    string query,
    ERAGDocumentType? documentType,
    int topK = 5,
    CancellationToken ct = default,
    string? userIdOrEmail = null,
    IReadOnlyCollection<string>? projects = null);
}
