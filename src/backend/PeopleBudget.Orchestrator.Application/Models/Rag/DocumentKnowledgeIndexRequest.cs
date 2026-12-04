using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
namespace PeopleBudget.Orchestrator.Application.Models.Rag;

public record DocumentKnowledgeIndexRequest(
  IReadOnlyCollection<string>? Categories = null,
  bool ForceFullReindex = false,
  Guid? ProjectId = null);

public record DocumentKnowledgeIndexResult(
  int SourcesIndexed,
  int FilesIndexed,
  int ChunksIndexed,
  IReadOnlyList<string> IndexedCategories,
  IReadOnlyList<string> Warnings,
  long RemovedChunks = 0);
