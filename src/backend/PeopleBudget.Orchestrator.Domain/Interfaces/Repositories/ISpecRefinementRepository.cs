using PeopleBudget.Orchestrator.Domain.Aggregates.SpecRefinement;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface ISpecRefinementRepository
{
  Task<SpecRefinement?> GetByIdAsync(Guid id, CancellationToken ct = default);

  /// <summary>Rascunho ativo por (issueKey, mode).</summary>
  Task<SpecRefinement?> GetByIssueAsync(string issueKey, ESpecRefinementMode mode, CancellationToken ct = default);

  /// <summary>Refinamento da mesma ISSUE e projeto da execucao, sem cruzar catalogos.</summary>
  Task<SpecRefinement?> GetByProjectIssueAsync(Guid projectId, string issueKey, ESpecRefinementMode mode, CancellationToken ct = default);

  /// <summary>Refinamentos mais recentes primeiro (historico de sessoes).
  /// includeInactive traz tambem os cancelados (isActive=false).
  /// <paramref name="projectId"/> (RIC-87): quando informado, restringe ao projeto
  /// (narrowing); null = todas as sessoes.
  ///
  /// <para><paramref name="squadScope"/> (RIC-235) decide QUEM e o dono do historico:
  /// null recorta por <paramref name="userId"/> (as sessoes de quem esta logado);
  /// preenchido recorta por <c>SquadId</c>, SUBSTITUINDO o corte por autor — equipe e
  /// mais amplo que "as minhas", e somar os dois filtros devolveria a visao individual.
  /// Colecao vazia nao devolve nada, que e a regra dura da RIC-181.</para></summary>
  Task<IReadOnlyList<SpecRefinement>> ListByUserAsync(
    Guid userId,
    int limit = 20,
    bool includeInactive = false,
    Guid? projectId = null,
    IReadOnlyCollection<Guid>? squadScope = null,
    CancellationToken ct = default);

  Task UpsertAsync(SpecRefinement refinement, CancellationToken ct = default);
}
