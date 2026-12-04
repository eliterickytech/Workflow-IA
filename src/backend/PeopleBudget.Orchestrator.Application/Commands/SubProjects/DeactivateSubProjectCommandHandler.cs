using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.SubProjects;

public class DeactivateSubProjectCommandHandler : IRequestHandler<DeactivateSubProjectCommand, SubProjectDto>
{
  private readonly IProjectRepository _projects;

  public DeactivateSubProjectCommandHandler(IProjectRepository projects)
  {
    _projects = projects;
  }

  public async Task<SubProjectDto> Handle(DeactivateSubProjectCommand command, CancellationToken ct)
  {
    var subId = new SubProjectId(Guid.Parse(command.Id));

    var project = await _projects.GetBySubProjectIdAsync(subId, ct)
      ?? throw new DomainException($"SubProject '{command.Id}' not found.");

    var sub = project.DeactivateSubProject(subId);

    await _projects.UpdateAsync(project, ct);
    return sub.ToDto();
  }
}
