using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.SubProjects;

public class UpdateSubProjectCommandHandler : IRequestHandler<UpdateSubProjectCommand, SubProjectDto>
{
  private readonly IProjectRepository _projects;

  public UpdateSubProjectCommandHandler(IProjectRepository projects)
  {
    _projects = projects;
  }

  public async Task<SubProjectDto> Handle(UpdateSubProjectCommand command, CancellationToken ct)
  {
    var subId = new SubProjectId(Guid.Parse(command.Id));

    var project = await _projects.GetBySubProjectIdAsync(subId, ct)
      ?? throw new DomainException($"SubProject '{command.Id}' not found.");

    var technologyId = string.IsNullOrWhiteSpace(command.Request.TechnologyId)
      ? null
      : TechnologyId.FromString(command.Request.TechnologyId);

    var sub = project.UpdateSubProject(
      subId,
      command.Request.Name,
      command.Request.DisplayName,
      command.Request.Description,
      technologyId,
      command.Request.RepoPath,
      command.ActorUserId);

    await _projects.UpdateAsync(project, ct);
    return sub.ToDto();
  }
}
