using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Application.Models.Rag;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

public interface IRagRetriever
{
  Task<IReadOnlyList<KnowledgeSearchResult>> SearchAsync(
    KnowledgeSearchRequest request,
    CancellationToken ct = default);
}
