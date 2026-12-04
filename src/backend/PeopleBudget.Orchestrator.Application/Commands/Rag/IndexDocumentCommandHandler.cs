using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Rag;

public class IndexDocumentCommandHandler
  : IRequestHandler<IndexDocumentCommand, IndexDocumentResponse>
{
  private readonly IDocumentIndexer _indexer;

  public IndexDocumentCommandHandler(IDocumentIndexer indexer)
  {
    _indexer = indexer;
  }

  public async Task<IndexDocumentResponse> Handle(
    IndexDocumentCommand command, CancellationToken ct)
  {
    var id = await _indexer.IndexAsync(
      command.Request.Content,
      command.Request.Source,
      command.Request.Category,
      command.Request.Metadata,
      command.Request.DocumentType,
      ct);

    return new IndexDocumentResponse(id.ToString());
  }
}

