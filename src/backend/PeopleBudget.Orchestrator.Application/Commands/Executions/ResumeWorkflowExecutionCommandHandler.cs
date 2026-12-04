using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Workflow;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions;

public class ResumeWorkflowExecutionCommandHandler
  : IRequestHandler<ResumeWorkflowExecutionCommand, ExecutionDto>
{
  private readonly IWorkflowExecutor _executor;

  public ResumeWorkflowExecutionCommandHandler(IWorkflowExecutor executor)
  {
    _executor = executor;
  }

  public async Task<ExecutionDto> Handle(
    ResumeWorkflowExecutionCommand command, CancellationToken ct)
  {
    var executionId = Guid.Parse(command.ExecutionId);
    var execution = await _executor.ResumeAsync(executionId, ct);
    return execution.ToDto();
  }
}

