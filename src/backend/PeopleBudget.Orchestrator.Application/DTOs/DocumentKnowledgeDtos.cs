namespace PeopleBudget.Orchestrator.Application.DTOs;

public record ReindexDocumentKnowledgeRequest(
  List<string>? Categories = null,
  bool ForceFullReindex = false);

public record ReindexDocumentKnowledgeResponse(
  int SourcesIndexed,
  int FilesIndexed,
  int ChunksIndexed,
  List<string> IndexedCategories,
  List<string> Warnings);
