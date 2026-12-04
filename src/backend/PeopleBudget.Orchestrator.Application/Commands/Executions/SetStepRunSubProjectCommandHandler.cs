using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions;

public class SetStepRunSubProjectCommandHandler
  : IRequestHandler<SetStepRunSubProjectCommand, ExecutionDto>
{
  private readonly IWorkflowExecutionRepository _executions;
  private readonly ISubProjectRepository _subProjects;

  public SetStepRunSubProjectCommandHandler(
    IWorkflowExecutionRepository executions,
    ISubProjectRepository subProjects)
  {
    _executions = executions;
    _subProjects = subProjects;
  }

  public async Task<ExecutionDto> Handle(SetStepRunSubProjectCommand cmd, CancellationToken ct)
  {
    var execution = await _executions.GetByIdAsync(cmd.ExecutionId, ct)
      ?? throw new DomainException($"Execution '{cmd.ExecutionId}' nao encontrada.");

    Guid? subProjectId = null;
    string? subProjectName = null;

    if (!string.IsNullOrWhiteSpace(cmd.SubProjectName))
    {
      var sp = await _subProjects.GetByNameAsync(cmd.SubProjectName, ct)
        ?? throw new DomainException($"SubProject '{cmd.SubProjectName}' nao encontrado.");
      subProjectId = sp.Id.Value;
      subProjectName = sp.Name;
    }

    execution.SetStepRunSubProject(cmd.StepRunId, subProjectId, subProjectName);
    await _executions.UpdateAsync(execution, ct);
    return execution.ToDto();
  }
}
