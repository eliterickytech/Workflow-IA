using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;

namespace PeopleBudget.Orchestrator.Application.Models.Rag;

public record MemoryDistillationResult(
  int EpisodicDocumentsCreated,
  string Summary);
