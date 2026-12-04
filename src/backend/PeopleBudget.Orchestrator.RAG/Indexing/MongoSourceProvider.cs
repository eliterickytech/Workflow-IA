using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.RAG.Indexing;

/// <summary>
/// Implementacao de <see cref="IRagSourceProvider"/> sobre a registry unica
/// <c>rag_folder_sources</c>. Resolve o slug do projeto ATIVO (claim do usuario -&gt;
/// <c>projects.slug</c>) e devolve os <c>path</c> registrados cujo 2o segmento e o slug
/// (ex.: <c>.ai/{slug}/stack</c>, <c>data/{slug}/out</c>). Os filtros include/exclude da
/// fonte NAO se aplicam aqui: no modo agentico o CLI le os diretorios inteiros do disco.
/// </summary>
public sealed class MongoSourceProvider : IRagSourceProvider
{
  private readonly IMongoCollection<RAGFolderSource> _sources;
  private readonly ICurrentUserService _currentUser;
  private readonly IProjectRepository _projects;

  public MongoSourceProvider(
    IMongoDatabase database,
    ICurrentUserService currentUser,
    IProjectRepository projects)
  {
    _sources = database.GetCollection<RAGFolderSource>("rag_folder_sources");
    _currentUser = currentUser;
    _projects = projects;
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<string>> GetActiveProjectFoldersAsync(CancellationToken ct = default)
  {
    if (_currentUser.ActiveProjectId is not { } projectId)
      return Array.Empty<string>();

    var project = await _projects.GetByIdAsync(new ProjectId(projectId), ct);
    var slug = project?.Slug;
    if (string.IsNullOrWhiteSpace(slug))
      return Array.Empty<string>();

    var all = await _sources.Find(FilterDefinition<RAGFolderSource>.Empty).ToListAsync(ct);

    return all
      .Select(source => source.Path)
      .Where(path => !string.IsNullOrWhiteSpace(path) && BelongsToSlug(path, slug))
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
      .ToList();
  }

  /// <summary>True quando o 2o segmento do path e o slug do projeto (a convencao
  /// <c>{raiz}/{slug}/**</c> usada por <c>.ai/</c> e <c>data/</c>).</summary>
  private static bool BelongsToSlug(string path, string slug)
  {
    var parts = path.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
    return parts.Length >= 2 && parts[1].Equals(slug, StringComparison.OrdinalIgnoreCase);
  }
}
