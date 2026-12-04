using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using NotificationAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Notification.Notification;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Notifications;

/// <summary>
/// Cobre o SystemHealthNotifier: cria uma notificacao por origem (catalog-drift /
/// index-health) quando ha problema, nao recria quando o conteudo nao mudou e
/// desativa quando a condicao e resolvida.
/// </summary>
public class SystemHealthNotifierTests
{
  private readonly ICatalogSyncService _catalog = Substitute.For<ICatalogSyncService>();
  private readonly IRagIndexReader _knowledge = Substitute.For<IRagIndexReader>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly INotificationRepository _notifications = Substitute.For<INotificationRepository>();
  private readonly INotificationNotifier _notifier = Substitute.For<INotificationNotifier>();
  private readonly ILogger<SystemHealthNotifier> _logger = Substitute.For<ILogger<SystemHealthNotifier>>();

  private readonly Guid _projectId = Guid.NewGuid();
  private readonly Guid _userId;

  public SystemHealthNotifierTests()
  {
    var membership = UserProjectMembership.Create(new ProjectId(_projectId), "u@x.com", "hash", null, "Usuario");
    var user = UserAggregate.CreateWithMembership(membership);
    _userId = user.Id.Value;

    IReadOnlyList<UserAggregate> users = new List<UserAggregate> { user };
    _users.ListAsync(Arg.Any<ProjectId?>(), Arg.Any<RoleId?>(), Arg.Any<bool?>(), Arg.Any<string?>(),
      Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns((users, users.Count));

    _catalog.GetStatusAsync(Arg.Any<CatalogSyncScope>(), Arg.Any<CancellationToken>())
      .Returns(new CatalogSyncStatus(true, null, Array.Empty<CatalogFamilyStatus>()));
    _knowledge.GetHealthAsync(Arg.Any<CancellationToken>())
      .Returns(Health(Array.Empty<SourceCoverageDto>()));
    _notifications.GetActiveBySourceAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns((NotificationAggregate?)null);
    _notifications.ListActiveBySourceAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<NotificationAggregate>)new List<NotificationAggregate>());
  }

  private SystemHealthNotifier NewNotifier()
    => new(_catalog, _knowledge, _users, _notifications, _notifier, _logger);

  private static KnowledgeHealthDto Health(IReadOnlyList<SourceCoverageDto> coverage)
    => new(0, 0, null, 0, 0, 0, 0, 0, null, 0, 0, 0,
      coverage, Array.Empty<TopDocumentDto>());

  private static CatalogSyncStatus Drift(int count)
    => new(true, null, new[] { new CatalogFamilyStatus("agents", "h", 10, count) });

  [Fact]
  public async Task Catalog_WithDrift_CreatesNotificationPerUser()
  {
    _catalog.GetStatusAsync(Arg.Any<CatalogSyncScope>(), Arg.Any<CancellationToken>()).Returns(Drift(3));

    await NewNotifier().RefreshAsync();

    await _notifications.Received(1).AddAsync(
      Arg.Is<NotificationAggregate>(n => n.SourceKey == SystemHealthNotifier.CatalogDriftSource
        && n.UserId == _userId && n.ProjectId == _projectId && n.Category == ENotificationCategory.Warning),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Catalog_NoDrift_DeactivatesExisting()
  {
    var existing = NotificationAggregate.Create(
      _projectId, _userId, "Catalogos fora de sincronia", "antigo",
      ENotificationCategory.Warning, SystemHealthNotifier.CatalogDriftSource);
    _notifications.ListActiveBySourceAsync(SystemHealthNotifier.CatalogDriftSource, Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<NotificationAggregate>)new List<NotificationAggregate> { existing });

    await NewNotifier().RefreshAsync();

    Assert.False(existing.IsActive);
    await _notifications.Received().UpdateAsync(existing, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Index_WithAttention_CreatesNotification_DistinctCount()
  {
    _knowledge.GetHealthAsync(Arg.Any<CancellationToken>()).Returns(
      Health(new[]
      {
        new SourceCoverageDto("docs", null, null, 1, 10, 10d),
        new SourceCoverageDto("docs", null, null, 2, 20, 10d),
        new SourceCoverageDto("guias", null, null, 1, 10, 10d)
      }));

    await NewNotifier().RefreshAsync();

    await _notifications.Received(1).AddAsync(
      Arg.Is<NotificationAggregate>(n => n.SourceKey == SystemHealthNotifier.IndexHealthSource
        && n.UserId == _userId && n.Content.Contains("2")),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Catalog_ExistingSameContent_NoCreateNoUpdate()
  {
    var title = "Catalogos fora de sincronia";
    var content = "3 item(ns) do catalogo divergem dos arquivos .ai/. Rode a sincronizacao em Configuracoes > Sincronizacao de catalogos.";
    var existing = NotificationAggregate.Create(
      _projectId, _userId, title, content, ENotificationCategory.Warning, SystemHealthNotifier.CatalogDriftSource);
    _catalog.GetStatusAsync(Arg.Any<CatalogSyncScope>(), Arg.Any<CancellationToken>()).Returns(Drift(3));
    _notifications.GetActiveBySourceAsync(_userId, SystemHealthNotifier.CatalogDriftSource, Arg.Any<CancellationToken>())
      .Returns(existing);

    await NewNotifier().RefreshAsync();

    await _notifications.DidNotReceive().AddAsync(Arg.Any<NotificationAggregate>(), Arg.Any<CancellationToken>());
    await _notifications.DidNotReceive().UpdateAsync(Arg.Any<NotificationAggregate>(), Arg.Any<CancellationToken>());
  }
}
