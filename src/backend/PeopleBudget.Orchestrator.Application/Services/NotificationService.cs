using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Notifications;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using NotificationAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Notification.Notification;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// Cria a notificacao (aggregate), persiste e publica ao destinatario via
/// <see cref="INotificationNotifier"/>. O push e best-effort: uma falha de tempo
/// real nao invalida a notificacao ja persistida (o sino recarrega via API).
/// </summary>
public sealed class NotificationService : INotificationService
{
  private readonly INotificationRepository _repository;
  private readonly INotificationNotifier _notifier;
  private readonly ILogger<NotificationService> _logger;

  public NotificationService(
    INotificationRepository repository,
    INotificationNotifier notifier,
    ILogger<NotificationService> logger)
  {
    _repository = repository;
    _notifier = notifier;
    _logger = logger;
  }

  public Task<NotificationDto> NotifyAsync(
    Guid userId,
    Guid projectId,
    string title,
    string content,
    ENotificationCategory category,
    CancellationToken ct = default)
    => NotifyAsync(userId, projectId, title, content, category, actionRoute: null, ct);

  public async Task<NotificationDto> NotifyAsync(
    Guid userId,
    Guid projectId,
    string title,
    string content,
    ENotificationCategory category,
    string? actionRoute,
    CancellationToken ct = default)
  {
    var notification = NotificationAggregate.Create(projectId, userId, title, content, category, null, actionRoute);
    await _repository.AddAsync(notification, ct);

    var dto = notification.ToDto();
    await PushBestEffortAsync(userId, dto, ct);
    return dto;
  }

  public async Task UpsertBySourceAsync(
    Guid userId,
    Guid projectId,
    string sourceKey,
    string title,
    string content,
    ENotificationCategory category,
    string? actionRoute = null,
    CancellationToken ct = default)
  {
    var existing = await _repository.GetActiveBySourceAsync(userId, sourceKey, ct);
    if (existing is null)
    {
      var created = NotificationAggregate.Create(projectId, userId, title, content, category, sourceKey, actionRoute);
      await _repository.AddAsync(created, ct);
      await PushBestEffortAsync(userId, created.ToDto(), ct);
      return;
    }

    var unchanged = existing.Title == title.Trim()
      && existing.Content == (content?.Trim() ?? string.Empty)
      && existing.Category == category
      && existing.ActionRoute == NotificationAggregate.NormalizeRoute(actionRoute);
    if (unchanged)
      return;

    existing.Refresh(title, content ?? string.Empty, category, actionRoute);
    await _repository.UpdateAsync(existing, ct);
    await PushBestEffortAsync(userId, existing.ToDto(), ct);
  }

  public async Task<int> ClearBySourceAsync(string sourceKey, Guid? userId = null, CancellationToken ct = default)
  {
    IReadOnlyList<NotificationAggregate> active;
    if (userId is { } owner)
    {
      var one = await _repository.GetActiveBySourceAsync(owner, sourceKey, ct);
      active = one is null ? Array.Empty<NotificationAggregate>() : [one];
    }
    else
    {
      active = await _repository.ListActiveBySourceAsync(sourceKey, ct);
    }

    foreach (var notification in active)
    {
      notification.Deactivate();
      await _repository.UpdateAsync(notification, ct);
    }

    return active.Count;
  }

  private async Task PushBestEffortAsync(Guid userId, NotificationDto dto, CancellationToken ct)
  {
    try
    {
      await _notifier.NotificationCreatedAsync(userId.ToString(), dto, ct);
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex,
        "Falha ao publicar notificacao {NotificationId} em tempo real para {UserId}.",
        dto.Id, userId);
    }
  }
}
