using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;

namespace PeopleBudget.Orchestrator.Application.Models.Rag;

public record KnowledgeSearchRequest(
  string Query,
  IReadOnlyCollection<string> Projects,
  string? ModuleScope = null,
  int TopK = 5,
  ERAGDocumentType? DocumentType = ERAGDocumentType.Documentation,
  string? UserIdOrEmail = null,
  bool BypassCache = false);

public record KnowledgeSearchResult(
  string Content,
  double Score,
  string Source,
  EKnowledgeLane Lane,
  double Confidence,
  double Freshness,
  IReadOnlyList<string> ProjectScope,
  IReadOnlyList<string> ModuleScope,
  bool HumanApproved,
  Dictionary<string, string>? Metadata = null);
