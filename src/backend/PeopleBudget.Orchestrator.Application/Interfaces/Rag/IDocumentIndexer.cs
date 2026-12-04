using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Application.Models.Rag;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

public interface IDocumentIndexer
{
  Task<Guid> IndexAsync(
    string content,
    string source,
    string category,
    Dictionary<string, string>? metadata = null,
    ERAGDocumentType documentType = ERAGDocumentType.Documentation,
    CancellationToken ct = default);

  Task DeleteAsync(Guid documentId, CancellationToken ct = default);

  async Task<IReadOnlyList<Guid>> IndexBatchAsync(
    IReadOnlyList<(string Content, Dictionary<string, string> Metadata)> chunks,
    string source, string category, CancellationToken ct = default)
  {
    var ids = new List<Guid>();
    foreach (var chunk in chunks)
      ids.Add(await IndexAsync(chunk.Content, source, category, chunk.Metadata, ct: ct));
    return ids;
  }
}
