using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;

namespace PeopleBudget.Orchestrator.Application.Models.Rag;

public record RAGSearchResult(
  string Content,
  double Score,
  string Source,
  Dictionary<string, string>? Metadata = null);
