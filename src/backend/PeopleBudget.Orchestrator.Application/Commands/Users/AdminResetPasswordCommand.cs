using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Users;

public record AdminResetPasswordCommand(
  string UserId,
  AdminResetPasswordRequest Request,
  string ActorUserId = "",
  string ActorEmail = "",
  string? ProjectId = null) : IRequest<Unit>;
