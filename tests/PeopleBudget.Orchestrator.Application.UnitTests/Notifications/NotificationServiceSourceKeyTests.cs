using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using NotificationAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Notification.Notification;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Notifications;

/// <summary>
/// Notificacao deduplicada por origem e rota de destino (RIC-280): uma ativa por (usuario,
/// origem), atualizada sem perder o "lida", apagada quando a condicao se resolve; a rota do
/// Portal vai junto e so aceita caminho interno.
/// </summary>
public class NotificationServiceSourceKeyTests
{
  private readonly INotificationRepository _repo = Substitute.For<INotificationRepository>();
  private readonly INotificationNotifier _notifier = Substitute.For<INotificationNotifier>();

  private NotificationService NewService()
    => new(_repo, _notifier, Substitute.For<ILogger<NotificationService>>());

  private readonly Guid _userId = Guid.NewGuid();
  private readonly Guid _projectId = Guid.NewGuid();

  [Fact]
  public async Task Upsert_SemAtiva_CriaComOrigemERotaEPublica()
  {
    _repo.GetActiveBySourceAsync(_userId, "bootstrap-outdated:x", Arg.Any<CancellationToken>())
      .Returns((NotificationAggregate?)null);

    await NewService().UpsertBySourceAsync(
      _userId, _projectId, "bootstrap-outdated:x", "AGENTS.md desatualizado", "corpo",
      ENotificationCategory.Warning, "/sync");

    await _repo.Received(1).AddAsync(
      Arg.Is<NotificationAggregate>(n => n.SourceKey == "bootstrap-outdated:x" && n.ActionRoute == "/sync" && !n.IsRead),
      Arg.Any<CancellationToken>());
    await _notifier.Received(1).NotificationCreatedAsync(
      _userId.ToString(), Arg.Is<NotificationDto>(d => d.ActionRoute == "/sync"), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Upsert_AtivaComConteudoDiferente_AtualizaSemReabrirLida()
  {
    var existing = NotificationAggregate.Create(_projectId, _userId, "antigo", "antigo", ENotificationCategory.Warning, "k", "/sync");
    existing.MarkAsRead();
    _repo.GetActiveBySourceAsync(_userId, "k", Arg.Any<CancellationToken>()).Returns(existing);

    await NewService().UpsertBySourceAsync(_userId, _projectId, "k", "novo", "novo corpo", ENotificationCategory.Warning, "/sync");

    await _repo.Received(1).UpdateAsync(existing, Arg.Any<CancellationToken>());
    await _repo.DidNotReceive().AddAsync(Arg.Any<NotificationAggregate>(), Arg.Any<CancellationToken>());
    Assert.Equal("novo", existing.Title);
    Assert.True(existing.IsRead);
  }

  [Fact]
  public async Task Upsert_AtivaIdentica_NaoFazNada()
  {
    var existing = NotificationAggregate.Create(_projectId, _userId, "t", "c", ENotificationCategory.Warning, "k", "/sync");
    _repo.GetActiveBySourceAsync(_userId, "k", Arg.Any<CancellationToken>()).Returns(existing);

    await NewService().UpsertBySourceAsync(_userId, _projectId, "k", "t", "c", ENotificationCategory.Warning, "/sync");

    await _repo.DidNotReceive().UpdateAsync(Arg.Any<NotificationAggregate>(), Arg.Any<CancellationToken>());
    await _notifier.DidNotReceiveWithAnyArgs().NotificationCreatedAsync(default!, default!, default);
  }

  [Fact]
  public async Task Clear_DeUmUsuario_DesativaSoADele()
  {
    var mine = NotificationAggregate.Create(_projectId, _userId, "t", "c", ENotificationCategory.Warning, "k");
    _repo.GetActiveBySourceAsync(_userId, "k", Arg.Any<CancellationToken>()).Returns(mine);

    var cleared = await NewService().ClearBySourceAsync("k", _userId);

    Assert.Equal(1, cleared);
    Assert.False(mine.IsActive);
    await _repo.DidNotReceive().ListActiveBySourceAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Clear_SemUsuario_DesativaDeTodos()
  {
    IReadOnlyList<NotificationAggregate> all =
    [
      NotificationAggregate.Create(_projectId, Guid.NewGuid(), "t", "c", ENotificationCategory.Warning, "k"),
      NotificationAggregate.Create(_projectId, Guid.NewGuid(), "t", "c", ENotificationCategory.Warning, "k"),
    ];
    _repo.ListActiveBySourceAsync("k", Arg.Any<CancellationToken>()).Returns(all);

    var cleared = await NewService().ClearBySourceAsync("k");

    Assert.Equal(2, cleared);
    Assert.All(all, n => Assert.False(n.IsActive));
  }

  [Fact]
  public async Task Notify_ComRota_ExpoeRotaNoDto()
  {
    var dto = await NewService().NotifyAsync(
      _userId, _projectId, "t", "c", ENotificationCategory.Info, "/sync?returnTo=/activities/1");

    Assert.Equal("/sync?returnTo=/activities/1", dto.ActionRoute);
  }

  /// <summary>Rota externa ou mal formada no sino e pior do que nenhuma: vira null.</summary>
  [Theory]
  [InlineData("https://evil.example/x")]
  [InlineData("//evil.example")]
  [InlineData("sync")]
  [InlineData("  ")]
  public void NormalizeRoute_RejeitaRotaForaDoPortal(string route)
  {
    Assert.Null(NotificationAggregate.NormalizeRoute(route));
  }

  [Fact]
  public void NormalizeRoute_AceitaCaminhoInterno()
  {
    Assert.Equal("/sync", NotificationAggregate.NormalizeRoute(" /sync "));
  }
}
