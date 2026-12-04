using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Application.Commands.Users;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Users;

// Cobre UnlockUserCommandHandler: id invalido, ausencia e chamada ao servico de lockout.
public class UnlockUserCommandHandlerTests
{
  private readonly IUserRepository _repository = Substitute.For<IUserRepository>();
  private readonly IAccountLockoutService _lockoutService = Substitute.For<IAccountLockoutService>();

  private UnlockUserCommandHandler NewHandler() => new(_repository, _lockoutService);

  [Fact]
  public async Task Handle_InvalidUserId_ThrowsUserNotFound()
  {
    var handler = NewHandler();
    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new UnlockUserCommand("nao-e-guid"), CancellationToken.None));
  }

  [Fact]
  public async Task Handle_UserNotFound_Throws()
  {
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
    var handler = NewHandler();

    await Assert.ThrowsAsync<UserNotFoundException>(() =>
      handler.Handle(new UnlockUserCommand(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  [Fact]
  public async Task Handle_HappyPath_CallsUnlockWithUserData()
  {
    var user = UserAggregate.CreateWithMembership(UserProjectMembership.Create(
      ProjectId.CreateNew(), "user@x.com", "hash", null, "Usuario"));
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var handler = NewHandler();

    var result = await handler.Handle(
      new UnlockUserCommand(user.Id.Value.ToString(), ActorUserId: "admin-id", ActorEmail: "admin@x.com"),
      CancellationToken.None);

    Assert.Equal(Unit.Value, result);
    await _lockoutService.Received(1).UnlockAsync(
      "user@x.com", user.Id.Value.ToString(), "admin-id", "admin@x.com", Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_NoActor_UsesUnknownFallback()
  {
    var user = UserAggregate.CreateWithMembership(UserProjectMembership.Create(
      ProjectId.CreateNew(), "user@x.com", "hash", null, "Usuario"));
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    var handler = NewHandler();

    await handler.Handle(new UnlockUserCommand(user.Id.Value.ToString()), CancellationToken.None);

    await _lockoutService.Received(1).UnlockAsync(
      "user@x.com", user.Id.Value.ToString(), "unknown", "unknown", Arg.Any<CancellationToken>());
  }
}
