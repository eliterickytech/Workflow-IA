using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Users;

public record UpdateUserCommand(
  string UserId,
  UpdateUserRequest Request,
  string ActorUserId = "",
  string ActorEmail = "",
  string? ProjectId = null) : IRequest<UserDto>;
