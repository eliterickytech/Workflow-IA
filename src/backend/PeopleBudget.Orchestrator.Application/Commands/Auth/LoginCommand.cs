using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Auth;

public record LoginCommand(LoginRequest Request) : IRequest<LoginResponse>;

