using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Users;

public record ChangePasswordCommand(
  string UserId,
  ChangePasswordRequest Request,
  string ActorUserId = "",
  string ActorEmail = "",
  string? ProjectId = null) : IRequest<Unit>;
