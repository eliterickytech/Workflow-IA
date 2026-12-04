using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Activities;

public record ExecuteActivityCommand(string Id, ExecuteActivityRequest? Request = null)
  : IRequest<ExecutionDto>;
