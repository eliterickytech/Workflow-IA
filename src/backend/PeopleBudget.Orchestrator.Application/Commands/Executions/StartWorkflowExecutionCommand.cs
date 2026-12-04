using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions;

public record StartWorkflowExecutionCommand(StartExecutionRequest Request)
  : IRequest<ExecutionDto>;

