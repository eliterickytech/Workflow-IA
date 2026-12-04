using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Users;

public record CreateUserCommand(CreateUserRequest Request, string? ProjectId = null) : IRequest<UserDto>;
