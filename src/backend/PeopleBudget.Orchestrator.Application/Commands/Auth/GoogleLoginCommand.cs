using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;

namespace PeopleBudget.Orchestrator.Application.Commands.Auth;

public record GoogleLoginCommand(GoogleLoginRequest Request) : IRequest<LoginResponse>;

