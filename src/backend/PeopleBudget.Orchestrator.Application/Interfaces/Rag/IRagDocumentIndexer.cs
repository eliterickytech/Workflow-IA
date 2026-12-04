using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

public interface IRagDocumentIndexer
{
  Task<DocumentKnowledgeIndexResult> IndexAsync(
    DocumentKnowledgeIndexRequest request,
    CancellationToken ct = default);
}
