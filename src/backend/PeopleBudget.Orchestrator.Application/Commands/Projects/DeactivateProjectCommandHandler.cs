using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Projects;

public class DeactivateProjectCommandHandler : IRequestHandler<DeactivateProjectCommand, ProjectDto>
{
  private readonly IProjectRepository _repository;

  public DeactivateProjectCommandHandler(IProjectRepository repository)
  {
    _repository = repository;
  }

  public async Task<ProjectDto> Handle(DeactivateProjectCommand command, CancellationToken ct)
  {
    var project = await _repository.GetByIdAsync(new ProjectId(Guid.Parse(command.Id)), ct)
      ?? throw new DomainException($"Project '{command.Id}' not found.");

    project.Deactivate();

    await _repository.UpdateAsync(project, ct);
    return project.ToDto();
  }
}
