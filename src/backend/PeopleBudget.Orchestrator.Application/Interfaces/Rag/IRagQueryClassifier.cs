using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Application.Models.Rag;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

public interface IRagQueryClassifier
{
  Task<ERetrievalStrategy> ClassifyAsync(
    string query,
    string? userIdOrEmail = null,
    CancellationToken ct = default);
}
