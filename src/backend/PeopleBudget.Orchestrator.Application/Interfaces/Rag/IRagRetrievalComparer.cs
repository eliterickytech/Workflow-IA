using PeopleBudget.Orchestrator.Application.Models.Rag;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

/// <summary>
/// Comparativo de recuperacao do "Pergunte para IA": roda a MESMA pergunta, no MESMO escopo
/// de projeto, so pela busca vetorial (<c>$vectorSearch</c>) e so pelo BM25 (<c>$search</c>)
/// na colecao <c>rag_documents</c>, em paralelo, para o usuario julgar a assertividade de cada
/// metodo.
///
/// <para>Diferente da busca do dia a dia, aqui nao ha cascata: sem vetor da pergunta o lado
/// vetorial volta <c>indisponivel</c> com o motivo, e nunca e preenchido pelo BM25 — senao o
/// comparativo compararia o BM25 com ele mesmo.</para>
/// </summary>
public interface IRagRetrievalComparer
{
  /// <summary>Executa os dois metodos e calcula as metricas de sobreposicao.</summary>
  /// <param name="question">Pergunta do usuario.</param>
  /// <param name="projects">Escopo de projeto (slugs); vazio usa o projeto ativo.</param>
  /// <param name="topK">Quantos trechos cada metodo devolve.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>O resultado de cada lado e as metricas.</returns>
  Task<RetrievalComparisonResult> CompareAsync(
    string question,
    IReadOnlyCollection<string>? projects,
    int topK,
    CancellationToken ct = default);
}
