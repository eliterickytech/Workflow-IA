using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Application.Models.Rag;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

public interface IRagMemoryDistiller
{
  Task<MemoryDistillationResult> DistillAsync(
    WorkflowExecution execution,
    CancellationToken ct = default);
}
