using PlaybookAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Playbook.Playbook;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

/// <summary>Persistencia dos playbooks (colecao <c>playbooks</c>).</summary>
public interface IPlaybookRepository
{
  Task<PlaybookAggregate?> GetByIdAsync(Guid id, CancellationToken ct = default);

  /// <summary>Lista do mais recente para o mais antigo.</summary>
  /// <param name="projectIds">Projetos visiveis; null = sem corte (Administrador Global).</param>
  /// <param name="isActive">Filtro de ativos/arquivados; null = todos.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task<IReadOnlyList<PlaybookAggregate>> ListAsync(
    IReadOnlyCollection<Guid>? projectIds, bool? isActive = null, CancellationToken ct = default);

  /// <summary>True quando ja existe playbook com o mesmo titulo (sem diferenciar maiusculas) no projeto.</summary>
  /// <param name="projectId">Projeto dono.</param>
  /// <param name="title">Titulo procurado.</param>
  /// <param name="excludeId">Playbook ignorado na comparacao (o proprio, numa edicao).</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task<bool> TitleExistsAsync(Guid projectId, string title, Guid? excludeId = null, CancellationToken ct = default);

  Task AddAsync(PlaybookAggregate playbook, CancellationToken ct = default);
  Task UpdateAsync(PlaybookAggregate playbook, CancellationToken ct = default);
}
