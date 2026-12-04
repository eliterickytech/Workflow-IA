using MediatR;
using NSubstitute;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.Commands.Preflight;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Preflight;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using NotificationAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Notification.Notification;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Preflight;

/// <summary>
/// Cobre VerifyUserReadinessCommandHandler (RIC-165): re-sonda a LLM padrao e concilia
/// as notificacoes de pre-requisito. LLM pronta => sem pendencia; nao autenticada =>
/// notifica; sem default => notifica "escolha uma LLM padrao".
/// </summary>
public class VerifyUserReadinessCommandHandlerTests
{
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly ILlmProviderCliStatusService _cliStatus = Substitute.For<ILlmProviderCliStatusService>();
  private readonly IMediator _mediator = Substitute.For<IMediator>();
  private readonly INotificationRepository _notifications = Substitute.For<INotificationRepository>();
  private readonly INotificationNotifier _notifier = Substitute.For<INotificationNotifier>();

  public VerifyUserReadinessCommandHandlerTests()
  {
    _currentUser.UserId.Returns(Guid.NewGuid());
    _currentUser.ActiveProjectId.Returns(Guid.NewGuid());
    _notifications.GetActiveBySourceAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns((NotificationAggregate?)null);
    _mediator.Send(Arg.Any<GetBasePreflightQuery>(), Arg.Any<CancellationToken>())
      .Returns(new BasePreflightDto(new List<PreflightItemDto>
      {
        new("node", "Runtime", Present: true, Detail: null, Installable: false),
      }));
  }

  private VerifyUserReadinessCommandHandler NewHandler()
    => new(_currentUser, _users, _cliStatus, _mediator, _notifications, _notifier);

  private void SetupUserWithDefault(AiProviderId? defaultId)
  {
    var membership = UserProjectMembership.Create(ProjectId.CreateNew(), "u@x.com", "hash", null, "User");
    var user = UserAggregate.CreateWithMembership(membership);
    if (defaultId is not null) user.SetDefaultLlmProvider(defaultId);
    user.SetResolvedToolPaths(new Dictionary<string, string> { ["node"] = @"C:\node.exe" });
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
  }

  private void SetupReprobe(AiProviderId providerId, bool installed, bool? authenticated)
    => _cliStatus.ReprobeAsync(providerId.Value, Arg.Any<Guid?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
      .Returns(new LlmProviderCliStatusDto(
        providerId.Value.ToString(), "copilot", "GitHub Copilot", null, null, "copilot",
        installed, authenticated, null, null, DateTime.UtcNow, IsDefault: true, HasApiToken: false, null));

  [Fact]
  public async Task Handle_DefaultReadyAndAuthenticated_NoPendingNotification()
  {
    var providerId = new AiProviderId(Guid.NewGuid());
    SetupUserWithDefault(providerId);
    SetupReprobe(providerId, installed: true, authenticated: true);

    var result = await NewHandler().Handle(new VerifyUserReadinessCommand(), CancellationToken.None);

    Assert.True(result.Ready);
    Assert.True(result.HasDefault);
    await _notifications.DidNotReceive().AddAsync(Arg.Any<NotificationAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_DefaultNotAuthenticated_CreatesNotification()
  {
    var providerId = new AiProviderId(Guid.NewGuid());
    SetupUserWithDefault(providerId);
    SetupReprobe(providerId, installed: true, authenticated: false);

    var result = await NewHandler().Handle(new VerifyUserReadinessCommand(), CancellationToken.None);

    Assert.False(result.Ready);
    await _notifications.Received(1).AddAsync(
      Arg.Is<NotificationAggregate>(n => n.SourceKey == VerifyUserReadinessCommandHandler.DefaultLlmSource),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_NoDefault_NotifiesToChooseDefault()
  {
    SetupUserWithDefault(null);

    var result = await NewHandler().Handle(new VerifyUserReadinessCommand(), CancellationToken.None);

    Assert.False(result.HasDefault);
    await _notifications.Received(1).AddAsync(
      Arg.Is<NotificationAggregate>(n => n.SourceKey == VerifyUserReadinessCommandHandler.DefaultLlmSource),
      Arg.Any<CancellationToken>());
    await _cliStatus.DidNotReceive().ReprobeAsync(
      Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
  }

  /// <summary>
  /// REGRESSAO: "nao verificavel" nao e queda. O copilot nao expoe status e guarda o token no
  /// credential store do Windows, entao o probe devolve null — e a verificacao pos-login
  /// abria pendencia "LLM padrao indisponivel" a cada carga de tela numa CLI que respondia.
  /// </summary>
  [Fact]
  public async Task Handle_DefaultNaoVerificavel_NaoAbrePendencia()
  {
    var providerId = new AiProviderId(Guid.NewGuid());
    SetupUserWithDefault(providerId);
    SetupReprobe(providerId, installed: true, authenticated: null);

    await NewHandler().Handle(new VerifyUserReadinessCommand(), CancellationToken.None);

    await _notifications.DidNotReceive().AddAsync(
      Arg.Is<NotificationAggregate>(n => n.SourceKey == VerifyUserReadinessCommandHandler.DefaultLlmSource),
      Arg.Any<CancellationToken>());
  }

  /// <summary>A verificacao de FUNDO nao pode forcar smoke: e chamada real de LLM e roda a
  /// cada carga de tela. O reteste explicito do slider continua forcando.</summary>
  [Fact]
  public async Task Handle_UsaReprobeDeFundo_SemForcarSmoke()
  {
    var providerId = new AiProviderId(Guid.NewGuid());
    SetupUserWithDefault(providerId);
    SetupReprobe(providerId, installed: true, authenticated: true);

    await NewHandler().Handle(new VerifyUserReadinessCommand(), CancellationToken.None);

    await _cliStatus.Received(1).ReprobeAsync(
      providerId.Value, Arg.Any<Guid?>(), false, Arg.Any<CancellationToken>());
  }
}
