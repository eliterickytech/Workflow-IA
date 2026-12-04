using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

/// <summary>Leitura das telas de administracao do conhecimento (RAG).</summary>
public interface IRagIndexReader
{
  Task<KnowledgeHealthDto> GetHealthAsync(CancellationToken ct = default);

  Task<RagDocumentsPageDto> ListDocumentsAsync(
    string? category, string? search, int page, int pageSize, CancellationToken ct = default);

  /// <summary>Detalhe de um arquivo: todos os chunks ordenados por chunkIndex.</summary>
  Task<RagDocumentDetailDto?> GetDocumentAsync(string source, CancellationToken ct = default);

  Task<IReadOnlyList<FolderSourceDto>> ListFolderSourcesAsync(CancellationToken ct = default);

}
