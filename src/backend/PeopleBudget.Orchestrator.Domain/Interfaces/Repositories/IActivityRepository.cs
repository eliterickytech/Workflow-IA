using PeopleBudget.Orchestrator.Domain.Aggregates.Activity;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface IActivityRepository
{
  Task<Activity?> GetByIdAsync(ActivityId id, CancellationToken ct = default);

  /// <summary>Atividade ATIVA pelo codigo da ISSUE (ex.: RIC-176). Base da projecao
  /// por atividade (ADR-001): projetar sem Activity existente e proibido.</summary>
  Task<Activity?> GetByCodeAsync(string code, CancellationToken ct = default);
  Task AddAsync(Activity activity, CancellationToken ct = default);
  Task UpdateAsync(Activity activity, CancellationToken ct = default);
  Task<bool> DeleteAsync(ActivityId id, CancellationToken ct = default);

  /// <summary>Lista paginada com filtros opcionais. <paramref name="allowedProjectIds"/>
  /// aplica o escopo por projeto (RIC-87): <c>null</c> = sem restricao (Administrador
  /// Global); lista vazia = nenhum projeto visivel (retorna vazio); caso contrario
  /// restringe a <c>ProjectId IN allowedProjectIds</c>. <paramref name="allowedSquadIds"/>
  /// aplica o escopo por squad (RIC-181), com a mesma semantica: <c>null</c> = sem
  /// corte (perfil nao restrito); vazia = nada visivel; senao restringe a
  /// <c>SquadId IN allowedSquadIds</c> — atividade sem squad fica fora. Ambos
  /// derivados no servidor a partir das memberships — nao burlaveis por query param.</summary>
  Task<(IReadOnlyList<Activity> Items, int Total)> ListAsync(
    string? status,
    string? search,
    string? createdBy,
    string? projectId,
    string? subProjectId,
    int page,
    int pageSize,
    IReadOnlyCollection<Guid>? allowedProjectIds,
    IReadOnlyCollection<Guid>? allowedSquadIds,
    CancellationToken ct = default);

  /// <summary>Contagem das atividades por situacao sobre TODO o conjunto que casa
  /// com os filtros (mesma base do <see cref="ListAsync"/>, porem ignorando status
  /// e paginacao). Usado pelos KPIs da tela de atividades — que nao podem ser
  /// derivados da pagina corrente, sob pena de contar so a amostra carregada.
  /// <paramref name="allowedProjectIds"/> e <paramref name="allowedSquadIds"/> aplicam
  /// os mesmos escopos por projeto e por squad do <see cref="ListAsync"/>.</summary>
  Task<ActivityStatusCounts> GetStatusCountsAsync(
    string? search,
    string? createdBy,
    string? projectId,
    string? subProjectId,
    IReadOnlyCollection<Guid>? allowedProjectIds,
    IReadOnlyCollection<Guid>? allowedSquadIds,
    CancellationToken ct = default);

  /// <summary>Ultimas atividades cadastradas (ordenadas por CreatedAt desc).</summary>
  Task<IReadOnlyList<Activity>> GetRecentAsync(int limit, CancellationToken ct = default);

  /// <summary>Atividades concluidas com LastExecutionCompletedAt &gt;= since.</summary>
  Task<IReadOnlyList<Activity>> GetCompletedSinceAsync(DateTime since, CancellationToken ct = default);

  /// <summary>Todas as atividades ATIVAS de um projeto. Base do painel operacional
  /// do time (<c>GetTeamDashboardQuery</c>), que filtra squad/status/data em memoria.
  /// Escopo por projeto ja aplicado; a squad e resolvida na camada de aplicacao.</summary>
  Task<IReadOnlyList<Activity>> GetActiveByProjectAsync(Guid projectId, CancellationToken ct = default);

  /// <summary>Ids das atividades pertencentes a um conjunto de squads (RIC-235).
  /// Existe porque as metricas do painel agregam <c>WorkflowExecution</c>, que nao
  /// carrega squad — o vinculo com a equipe se faz pelo <c>ActivityId</c>, entao o
  /// painel precisa da lista de ids antes de consultar as execucoes.
  ///
  /// <para>Projeta apenas o <c>_id</c>: o conjunto costuma ser grande e nada mais do
  /// documento e usado. <paramref name="allowedProjectIds"/> aplica o escopo de projeto
  /// (RIC-87) com a mesma semantica do <see cref="ListAsync"/>. Inclui atividade inativa,
  /// porque a execucao dela continua contando na serie historica.</para></summary>
  Task<IReadOnlyList<Guid>> GetIdsBySquadsAsync(
    IReadOnlyCollection<Guid> squadIds,
    IReadOnlyCollection<Guid>? allowedProjectIds,
    CancellationToken ct = default);
}

/// <summary>Contagens agregadas das atividades por situacao derivada (mesma regra
/// da UI: <c>Pendente</c> = ativa sem status ou status Pending). So conta as ativas
/// nos baldes de situacao; inativas viram <see cref="Inactive"/>. <see cref="Total"/>
/// inclui todas (ativas + inativas) que casam com o filtro.</summary>
public record ActivityStatusCounts(
  int Total,
  int Pending,
  int Running,
  int Completed,
  int Failed,
  int Inactive);
