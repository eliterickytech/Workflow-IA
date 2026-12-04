using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Application.DTOs;

public record RAGSearchResultDto(
  string Content,
  double Score,
  string Source,
  Dictionary<string, string>? Metadata,
  string? Lane = null,
  double? Confidence = null,
  double? Freshness = null,
  List<string>? ProjectScope = null,
  List<string>? ModuleScope = null,
  bool? HumanApproved = null);

public record IndexDocumentRequest(
  string Content,
  string Source,
  string Category,
  Dictionary<string, string>? Metadata = null,
  ERAGDocumentType DocumentType = ERAGDocumentType.Documentation);

public record IndexDocumentResponse(string DocumentId);

public record SearchDocumentsRequest(
  string Query,
  int TopK = 5,
  ERAGDocumentType? DocumentType = ERAGDocumentType.Documentation);
