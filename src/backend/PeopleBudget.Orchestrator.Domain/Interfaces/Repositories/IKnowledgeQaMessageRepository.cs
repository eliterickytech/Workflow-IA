using PeopleBudget.Orchestrator.Domain.Aggregates.KnowledgeQa;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface IKnowledgeQaMessageRepository
{
  /// <summary>Historico do usuario, do mais antigo para o mais novo (ordem de leitura
  /// da conversa), limitado aos <paramref name="limit"/> mais recentes.</summary>
  Task<IReadOnlyList<KnowledgeQaMessage>> ListByUserAsync(
    Guid userId,
    Guid? projectId,
    int limit = 50,
    CancellationToken ct = default);

  Task<KnowledgeQaMessage?> GetByIdAsync(KnowledgeQaMessageId id, CancellationToken ct = default);

  Task AddAsync(KnowledgeQaMessage message, CancellationToken ct = default);

  Task DeleteAsync(KnowledgeQaMessageId id, CancellationToken ct = default);

  /// <summary>Grava so o voto do comparativo (<c>comparison.vote</c> e <c>comparison.votedAt</c>)
  /// da troca, sem regravar as respostas.</summary>
  Task SaveComparisonVoteAsync(KnowledgeQaMessage message, CancellationToken ct = default);

  /// <summary>Placar dos comparativos Vetorial x BM25 do projeto, opcionalmente so de um usuario.</summary>
  /// <param name="projectId">Projeto ativo; nulo agrega as trocas sem projeto.</param>
  /// <param name="userId">Usuario; nulo agrega o projeto inteiro.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Totais, votos por vencedor e tempos medios.</returns>
  Task<KnowledgeQaComparisonStats> GetComparisonStatsAsync(
    Guid? projectId,
    Guid? userId,
    CancellationToken ct = default);
}
