using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

/// <summary>
/// Log de consultas ao conhecimento (rag_query_logs) — alimenta os KPIs de
/// "Uso do Indice" e "HitAte das Buscas" na Saude do Indice. Fire-and-forget:
/// NUNCA lanca nem atrasa a busca (best effort).
/// </summary>
public interface IRagQueryLogger
{
  /// <param name="origin">rag-search | ask-ai | agent-retrieval.</param>
  /// <param name="results">(Source, Score) dos itens retornados.</param>
  void Log(string origin, string query, IReadOnlyList<(string Source, double Score)> results);
}
