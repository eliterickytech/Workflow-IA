using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Application.Queries.Rag;

/// <summary>
/// Busca LEXICAL (termo a termo), irma de <see cref="SearchDocumentsQuery"/>.
///
/// <para>O motor ja existia em <see cref="IRagTextSearch"/> e nao tinha rota: so era
/// alcancavel como degradacao interna, quando a busca vetorial nao estava disponivel. Expor
/// as duas separadamente permite comparar as estrategias sobre o mesmo corpus — e e o
/// primeiro passo para o RAG por text search puro conviver com o vetorial.</para>
/// </summary>
/// <param name="Query">Texto da busca.</param>
/// <param name="TopK">Quantos trechos devolver.</param>
/// <param name="Mode">Lane a filtrar; null busca em todas as que tem dados.</param>
public record SearchTextQuery(string Query, int TopK = 6, ERAGDocumentType? Mode = null)
  : IRequest<IReadOnlyList<KeywordKnowledgeHit>>;

/// <summary>Executa a busca lexical pela porta, sem tocar em embedding.</summary>
public sealed class SearchTextQueryHandler(IRagTextSearch search)
  : IRequestHandler<SearchTextQuery, IReadOnlyList<KeywordKnowledgeHit>>
{
  public Task<IReadOnlyList<KeywordKnowledgeHit>> Handle(
    SearchTextQuery query, CancellationToken ct)
    => search.SearchAsync(query.Query, query.Mode, query.TopK, ct);
}
