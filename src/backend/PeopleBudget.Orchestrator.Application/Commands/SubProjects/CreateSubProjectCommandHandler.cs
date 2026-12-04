using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.SubProjects;

public class CreateSubProjectCommandHandler : IRequestHandler<CreateSubProjectCommand, SubProjectDto>
{
  private readonly IProjectRepository _projects;

  public CreateSubProjectCommandHandler(IProjectRepository projects)
  {
    _projects = projects;
  }

  public async Task<SubProjectDto> Handle(CreateSubProjectCommand command, CancellationToken ct)
  {
    var req = command.Request;

    var project = await _projects.GetByIdAsync(ProjectId.FromString(req.ProjectId), ct)
      ?? throw new DomainException($"Project '{req.ProjectId}' not found.");

    var technologyId = string.IsNullOrWhiteSpace(req.TechnologyId)
      ? null
      : TechnologyId.FromString(req.TechnologyId);

    var sub = project.AddSubProject(
      req.Name,
      req.DisplayName,
      req.Description,
      technologyId,
      req.RepoPath,
      command.ActorUserId);

    await _projects.UpdateAsync(project, ct);
    return sub.ToDto();
  }
}
