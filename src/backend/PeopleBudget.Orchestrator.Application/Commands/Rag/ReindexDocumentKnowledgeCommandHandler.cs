using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Rag;

public class ReindexDocumentKnowledgeCommandHandler
  : IRequestHandler<ReindexDocumentKnowledgeCommand, ReindexDocumentKnowledgeResponse>
{
  private readonly IRagDocumentIndexer _indexer;
  private readonly IRagProjectScopeResolver? _scopeResolver;

  public ReindexDocumentKnowledgeCommandHandler(IRagDocumentIndexer indexer, IRagProjectScopeResolver? scopeResolver = null)
  {
    _indexer = indexer;
    _scopeResolver = scopeResolver;
  }

  public async Task<ReindexDocumentKnowledgeResponse> Handle(
    ReindexDocumentKnowledgeCommand command,
    CancellationToken ct)
  {
    var scope = _scopeResolver is null ? null : await _scopeResolver.ResolveAsync(null, ct);
    var result = await _indexer.IndexAsync(
      new DocumentKnowledgeIndexRequest(
        command.Request.Categories,
        command.Request.ForceFullReindex,
        scope is { AllProjects: false } ? scope.ProjectIds.Single() : null),
      ct);

    return new ReindexDocumentKnowledgeResponse(
      result.SourcesIndexed,
      result.FilesIndexed,
      result.ChunksIndexed,
      result.IndexedCategories.ToList(),
      result.Warnings.ToList());
  }
}
