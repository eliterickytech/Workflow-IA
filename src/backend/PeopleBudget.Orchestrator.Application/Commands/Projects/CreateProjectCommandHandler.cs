using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Projects;

public class CreateProjectCommandHandler : IRequestHandler<CreateProjectCommand, ProjectDto>
{
  private readonly IProjectRepository _repository;

  public CreateProjectCommandHandler(IProjectRepository repository)
  {
    _repository = repository;
  }

  public async Task<ProjectDto> Handle(CreateProjectCommand command, CancellationToken ct)
  {
    var req = command.Request;

    var project = Project.Create(
      req.Name,
      req.Slug,
      req.Description,
      command.ActorUserId);

    project.SetCapabilities(
      ProjectCapabilityParser.ParseTracker(req.Tracker),
      ProjectCapabilityParser.ParseRepository(req.Repository),
      command.ActorUserId);

    await _repository.AddAsync(project, ct);
    return project.ToDto();
  }
}
