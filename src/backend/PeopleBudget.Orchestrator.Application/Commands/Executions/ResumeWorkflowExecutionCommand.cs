using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions;

public record ResumeWorkflowExecutionCommand(string ExecutionId) : IRequest<ExecutionDto>;

