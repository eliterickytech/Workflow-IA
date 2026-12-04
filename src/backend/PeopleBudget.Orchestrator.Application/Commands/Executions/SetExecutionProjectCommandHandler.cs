using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions;

public class SetExecutionProjectCommandHandler
  : IRequestHandler<SetExecutionProjectCommand, ExecutionDto>
{
  private readonly IWorkflowExecutionRepository _repository;
  private readonly IProjectRepository _projectRepository;

  public SetExecutionProjectCommandHandler(
    IWorkflowExecutionRepository repository,
    IProjectRepository projectRepository)
  {
    _repository = repository;
    _projectRepository = projectRepository;
  }

  public async Task<ExecutionDto> Handle(SetExecutionProjectCommand cmd, CancellationToken ct)
  {
    var execution = await _repository.GetByIdAsync(cmd.ExecutionId, ct)
      ?? throw new ExecutionNotFoundException(cmd.ExecutionId.ToString());

    if (string.IsNullOrWhiteSpace(cmd.ProjectName))
      throw new ArgumentException("ProjectName is required.", nameof(cmd.ProjectName));

    var project = await _projectRepository.GetByNameAsync(cmd.ProjectName, ct)
      ?? throw new ArgumentException($"Project '{cmd.ProjectName}' not found.", nameof(cmd.ProjectName));

    execution.SetProject(project.Id.Value, project.Name);
    await _repository.UpdateAsync(execution, ct);
    return execution.ToDto();
  }
}
