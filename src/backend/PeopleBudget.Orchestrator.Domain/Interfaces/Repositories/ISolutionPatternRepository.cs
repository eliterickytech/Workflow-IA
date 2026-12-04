using SolutionPatternAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.SolutionPattern.SolutionPattern;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

/// <summary>Persistencia dos padroes de solucao (colecao <c>solution_patterns</c>).</summary>
public interface ISolutionPatternRepository
{
  Task<SolutionPatternAggregate?> GetByIdAsync(Guid id, CancellationToken ct = default);

  /// <summary>Lista do mais recente para o mais antigo.</summary>
  /// <param name="projectIds">Projetos visiveis; null = sem corte (Administrador Global).</param>
  /// <param name="isActive">Filtro de ativos/arquivados; null = todos.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task<IReadOnlyList<SolutionPatternAggregate>> ListAsync(
    IReadOnlyCollection<Guid>? projectIds, bool? isActive = null, CancellationToken ct = default);

  /// <summary>True quando ja existe padrao com o mesmo titulo (sem diferenciar maiusculas) no projeto.</summary>
  /// <param name="projectId">Projeto dono.</param>
  /// <param name="title">Titulo procurado.</param>
  /// <param name="excludeId">Padrao ignorado na comparacao (o proprio, numa edicao).</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task<bool> TitleExistsAsync(Guid projectId, string title, Guid? excludeId = null, CancellationToken ct = default);

  Task AddAsync(SolutionPatternAggregate pattern, CancellationToken ct = default);
  Task UpdateAsync(SolutionPatternAggregate pattern, CancellationToken ct = default);
}
