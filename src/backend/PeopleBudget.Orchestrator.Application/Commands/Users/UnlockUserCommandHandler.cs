using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Users;

public class UnlockUserCommandHandler : IRequestHandler<UnlockUserCommand, Unit>
{
  private readonly IUserRepository _repository;
  private readonly IAccountLockoutService _lockoutService;

  public UnlockUserCommandHandler(
    IUserRepository repository,
    IAccountLockoutService lockoutService)
  {
    _repository = repository;
    _lockoutService = lockoutService;
  }

  public async Task<Unit> Handle(UnlockUserCommand command, CancellationToken ct)
  {
    UserId userId;
    try
    {
      userId = UserId.FromString(command.UserId);
    }
    catch (FormatException)
    {
      throw new UserNotFoundException(command.UserId);
    }

    var user = await _repository.GetByIdAsync(userId, ct)
      ?? throw new UserNotFoundException(command.UserId);

    await _lockoutService.UnlockAsync(
      targetEmail: user.PrimaryEmail,
      targetUserId: user.Id.Value.ToString(),
      actorUserId: NonEmpty(command.ActorUserId, "unknown"),
      actorEmail: NonEmpty(command.ActorEmail, "unknown"),
      ct: ct);

    return Unit.Value;
  }

  private static string NonEmpty(string? primary, string fallback)
    => string.IsNullOrWhiteSpace(primary) ? fallback : primary;
}
