using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Application.Queries.Rag;

public record SearchDocumentsQuery(
  string Query,
  int TopK = 5,
  ERAGDocumentType? DocumentType = null,
  List<string>? Projects = null,
  string? ModuleScope = null,
  string? UserIdOrEmail = null)
  : IRequest<IReadOnlyList<RAGSearchResultDto>>;

public class SearchDocumentsQueryHandler
  : IRequestHandler<SearchDocumentsQuery, IReadOnlyList<RAGSearchResultDto>>
{
  private readonly IRagRetriever _knowledgeRetrievalService;

  public SearchDocumentsQueryHandler(IRagRetriever knowledgeRetrievalService)
  {
    _knowledgeRetrievalService = knowledgeRetrievalService;
  }

  public async Task<IReadOnlyList<RAGSearchResultDto>> Handle(
    SearchDocumentsQuery query, CancellationToken ct)
  {
    var results = await _knowledgeRetrievalService.SearchAsync(
      new KnowledgeSearchRequest(
        query.Query,
        query.Projects ?? new List<string>(),
        query.ModuleScope,
        query.TopK,
        query.DocumentType,
        query.UserIdOrEmail),
      ct);

    return results.Select(r => new RAGSearchResultDto(
      r.Content,
      r.Score,
      r.Source,
      r.Metadata,
      r.Lane.ToString(),
      r.Confidence,
      r.Freshness,
      r.ProjectScope.ToList(),
      r.ModuleScope.ToList(),
      r.HumanApproved
    )).ToList();
  }
}
