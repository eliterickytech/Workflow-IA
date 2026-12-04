using MediatR;

namespace PeopleBudget.Orchestrator.Application.Commands.Users;

public record DeleteUserCommand(
  string UserId,
  string ActorUserId = "",
  string ActorEmail = "",
  string? ProjectId = null) : IRequest<Unit>;
