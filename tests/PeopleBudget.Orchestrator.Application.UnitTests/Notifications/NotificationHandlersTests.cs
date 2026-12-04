using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.Commands.Notifications;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Notifications;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using NotificationAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Notification.Notification;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Notifications;

/// <summary>
/// Cobre o servico e os handlers de notificacao (RIC-96): criacao (persiste +
/// push best-effort), listagem com contador, marcar-como-lida com dono e
/// marcar-todas.
/// </summary>
public class NotificationHandlersTests
{
  private readonly INotificationRepository _repo = Substitute.For<INotificationRepository>();
  private readonly INotificationNotifier _notifier = Substitute.For<INotificationNotifier>();
  private readonly ILogger<NotificationService> _logger = Substitute.For<ILogger<NotificationService>>();

  private NotificationService NewService() => new(_repo, _notifier, _logger);

  private static NotificationAggregate Sample(Guid? userId = null)
    => NotificationAggregate.Create(
      Guid.NewGuid(), userId ?? Guid.NewGuid(), "Titulo", "Corpo", ENotificationCategory.Success);

  [Fact]
  public async Task Notify_PersistsPushesAndReturnsDto()
  {
    var userId = Guid.NewGuid();
    var projectId = Guid.NewGuid();

    var dto = await NewService().NotifyAsync(
      userId, projectId, "Atividade concluida", "Corpo", ENotificationCategory.Success, CancellationToken.None);

    await _repo.Received(1).AddAsync(Arg.Any<NotificationAggregate>(), Arg.Any<CancellationToken>());
    await _notifier.Received(1).NotificationCreatedAsync(
      userId.ToString(), Arg.Any<NotificationDto>(), Arg.Any<CancellationToken>());
    Assert.Equal(userId.ToString(), dto.UserId);
    Assert.Equal(projectId.ToString(), dto.ProjectId);
    Assert.Equal("Atividade concluida", dto.Title);
    Assert.Equal("Success", dto.Category);
    Assert.False(dto.IsRead);
  }

  [Fact]
  public async Task Notify_WhenPushFails_StillPersistsAndReturns()
  {
    _notifier.NotificationCreatedAsync(Arg.Any<string>(), Arg.Any<NotificationDto>(), Arg.Any<CancellationToken>())
      .Returns(Task.FromException(new InvalidOperationException("hub down")));

    var dto = await NewService().NotifyAsync(
      Guid.NewGuid(), Guid.NewGuid(), "T", "C", ENotificationCategory.Info, CancellationToken.None);

    Assert.NotNull(dto);
    await _repo.Received(1).AddAsync(Arg.Any<NotificationAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task List_ReturnsItemsAndUnreadCount()
  {
    var userId = Guid.NewGuid();
    IReadOnlyList<NotificationAggregate> items = new List<NotificationAggregate> { Sample(userId), Sample(userId) };
    _repo.ListByUserAsync(userId, null, false, 1, 20, Arg.Any<CancellationToken>()).Returns((items, 2));
    _repo.CountUnreadAsync(userId, null, Arg.Any<CancellationToken>()).Returns(2);

    var handler = new ListMyNotificationsQueryHandler(_repo);
    var result = await handler.Handle(new ListMyNotificationsQuery(userId), CancellationToken.None);

    Assert.Equal(2, result.Total);
    Assert.Equal(2, result.UnreadCount);
    Assert.Equal(2, result.Items.Count);
  }

  [Fact]
  public async Task MarkRead_WhenOwner_MarksAndReturnsTrue()
  {
    var userId = Guid.NewGuid();
    var notification = Sample(userId);
    _repo.GetByIdAsync(Arg.Any<NotificationId>(), Arg.Any<CancellationToken>()).Returns(notification);

    var handler = new MarkNotificationReadCommandHandler(_repo);
    var ok = await handler.Handle(new MarkNotificationReadCommand(userId, notification.Id.Value), CancellationToken.None);

    Assert.True(ok);
    Assert.True(notification.IsRead);
    await _repo.Received(1).UpdateAsync(notification, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task MarkRead_WhenNotOwner_ReturnsFalseAndDoesNotUpdate()
  {
    var notification = Sample(Guid.NewGuid());
    _repo.GetByIdAsync(Arg.Any<NotificationId>(), Arg.Any<CancellationToken>()).Returns(notification);

    var handler = new MarkNotificationReadCommandHandler(_repo);
    var ok = await handler.Handle(
      new MarkNotificationReadCommand(Guid.NewGuid(), notification.Id.Value), CancellationToken.None);

    Assert.False(ok);
    await _repo.DidNotReceive().UpdateAsync(Arg.Any<NotificationAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task MarkRead_WhenNotFound_ReturnsFalse()
  {
    _repo.GetByIdAsync(Arg.Any<NotificationId>(), Arg.Any<CancellationToken>()).Returns((NotificationAggregate?)null);

    var handler = new MarkNotificationReadCommandHandler(_repo);
    var ok = await handler.Handle(
      new MarkNotificationReadCommand(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None);

    Assert.False(ok);
  }

  [Fact]
  public async Task MarkAllRead_DelegatesToRepositoryAndReturnsCount()
  {
    var userId = Guid.NewGuid();
    _repo.MarkAllReadAsync(userId, null, Arg.Any<CancellationToken>()).Returns(5);

    var handler = new MarkAllNotificationsReadCommandHandler(_repo);
    var affected = await handler.Handle(new MarkAllNotificationsReadCommand(userId), CancellationToken.None);

    Assert.Equal(5, affected);
  }
}
