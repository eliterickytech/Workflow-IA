using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.SubProjects;

public class UpdateSubProjectDiagramCommandHandler : IRequestHandler<UpdateSubProjectDiagramCommand, SubProjectDto>
{
  private readonly IProjectRepository _projects;
  private readonly ICurrentUserService _currentUser;

  public UpdateSubProjectDiagramCommandHandler(IProjectRepository projects, ICurrentUserService currentUser)
  {
    _projects = projects;
    _currentUser = currentUser;
  }

  public async Task<SubProjectDto> Handle(UpdateSubProjectDiagramCommand command, CancellationToken ct)
  {
    var subId = new SubProjectId(Guid.Parse(command.SubProjectId));
    var diagramId = new SubProjectDiagramId(Guid.Parse(command.DiagramId));

    var project = await _projects.GetBySubProjectIdAsync(subId, ct)
      ?? throw new DomainException($"SubProject '{command.SubProjectId}' not found.");

    CatalogWritePolicy.EnsureCanEdit(_currentUser, project.Id.Value);

    var sub = project.UpdateSubProjectDiagram(
      subId,
      diagramId,
      command.Request.Name,
      command.Request.Content,
      command.Request.Format);

    await _projects.UpdateAsync(project, ct);
    return sub.ToDto();
  }
}
