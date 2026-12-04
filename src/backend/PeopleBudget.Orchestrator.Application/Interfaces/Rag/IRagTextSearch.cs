using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Application.Models.Rag;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

/// <summary>
/// Busca por PALAVRA-CHAVE (texto/regex) sobre as colecoes da base de conhecimento
/// (rag_documents, rag_execution_memories, rag_solution_patterns, ...), SEM
/// depender de embeddings/OpenAI. Usada pela feature "Pergunte para IA" (RIC-20)
/// para funcionar em ambientes sem API key. Complementar ao
/// <see cref="IRagRetriever"/> (vetorial/hibrido).
/// </summary>
public interface IRagTextSearch
{
  /// <summary>Retorna os melhores trechos que casam com a pergunta por palavra-chave.
  /// <paramref name="mode"/> filtra a lane (null = todas as lanes com dados).</summary>
  Task<IReadOnlyList<KeywordKnowledgeHit>> SearchAsync(
    string query,
    ERAGDocumentType? mode,
    int topK = 6,
    CancellationToken ct = default);
}
