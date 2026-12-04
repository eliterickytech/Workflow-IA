using NotificationAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Notification.Notification;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

public interface INotificationRepository
{
  Task<NotificationAggregate?> GetByIdAsync(NotificationId id, CancellationToken ct = default);
  Task AddAsync(NotificationAggregate notification, CancellationToken ct = default);
  Task UpdateAsync(NotificationAggregate notification, CancellationToken ct = default);

  /// <summary>Notificacoes ativas de um usuario (opcionalmente restritas a um
  /// projeto), ordenadas por CreatedAt desc, paginadas. Retorna o total ativo
  /// para paginacao.</summary>
  Task<(IReadOnlyList<NotificationAggregate> Items, int Total)> ListByUserAsync(
    Guid userId,
    Guid? projectId,
    bool unreadOnly,
    int page,
    int pageSize,
    CancellationToken ct = default);

  /// <summary>Quantidade de notificacoes ativas e nao lidas do usuario
  /// (opcionalmente restrita a um projeto). Alimenta o badge do sino.</summary>
  Task<int> CountUnreadAsync(Guid userId, Guid? projectId, CancellationToken ct = default);

  /// <summary>Marca todas as notificacoes ativas nao lidas do usuario como lidas.
  /// Retorna quantas foram afetadas.</summary>
  Task<int> MarkAllReadAsync(Guid userId, Guid? projectId, CancellationToken ct = default);

  /// <summary>Notificacao ATIVA de uma origem de sistema (<c>SourceKey</c>) para um
  /// usuario. Usada para deduplicar: existe no maximo uma por (usuario, origem).
  /// Null se nao houver.</summary>
  Task<NotificationAggregate?> GetActiveBySourceAsync(Guid userId, string sourceKey, CancellationToken ct = default);

  /// <summary>Todas as notificacoes ATIVAS de uma origem de sistema
  /// (<c>SourceKey</c>), de todos os usuarios. Usada para desativar em massa quando
  /// a condicao de saude e resolvida.</summary>
  Task<IReadOnlyList<NotificationAggregate>> ListActiveBySourceAsync(string sourceKey, CancellationToken ct = default);
}
