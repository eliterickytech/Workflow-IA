using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
namespace PeopleBudget.Orchestrator.Application.Models.Rag;

public sealed record KnowledgeHealthDto(
  long TotalDocuments,
  long TotalFolderSources,
  DateTime? LastIndexedAt,
  long IndexedFiles,
  long EligibleFiles,
  double CoveragePct,
  long RetrievedDistinct,
  double UsagePct,
  double? HitRatePct,
  long QueryCount,
  int EmbeddingDims,
  int TotalSources,
  IReadOnlyList<SourceCoverageDto> SourceCoverage,
  IReadOnlyList<TopDocumentDto> TopDocuments);

public sealed record CategoryCoverageDto(string Category, long Count);

/// <summary>Cobertura por fonte (pasta de documentos indexada).</summary>
public sealed record SourceCoverageDto(
  string Name,
  string? Category,
  string? Description,
  long IndexedFiles,
  long EligibleFiles,
  double Pct);

/// <summary>Documento mais recuperado nas consultas dos ultimos 30 dias.</summary>
public sealed record TopDocumentDto(string Label, long Count);

/// <summary>UM ARQUIVO indexado (agrupamento dos chunks por source): a colecao
/// rag_documents guarda 1 doc POR CHUNK — a tela mostra o grao de arquivo.</summary>
public sealed record RagDocumentListItemDto(
  string Source,
  string Category,
  string? Module,
  string? Topic,
  int Chunks,
  long TotalLength,
  DateTime LastIndexedAt);

public sealed record RagChunkContentDto(int Index, string Content);

public sealed record RagDocumentDetailDto(
  string Source,
  string Category,
  string? Module,
  string? Topic,
  DateTime LastIndexedAt,
  IReadOnlyList<RagChunkContentDto> Chunks);

public sealed record RagDocumentsPageDto(
  IReadOnlyList<RagDocumentListItemDto> Items,
  long Total,
  IReadOnlyList<CategoryCoverageDto> Categories);

public sealed record FolderSourceDto(
  string Id,
  string Path,
  string Category,
  string? Description,
  bool Recursive,
  IReadOnlyList<string> Extensions,
  DateTime CreatedAt);
