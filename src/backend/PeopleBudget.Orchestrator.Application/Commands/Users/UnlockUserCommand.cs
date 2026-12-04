using MediatR;

namespace PeopleBudget.Orchestrator.Application.Commands.Users;

public record UnlockUserCommand(
  string UserId,
  string ActorUserId = "",
  string ActorEmail = "") : IRequest<Unit>;
