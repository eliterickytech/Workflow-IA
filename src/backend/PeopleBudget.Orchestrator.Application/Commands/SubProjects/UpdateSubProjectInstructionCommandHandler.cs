using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.SubProjects;

public class UpdateSubProjectInstructionCommandHandler : IRequestHandler<UpdateSubProjectInstructionCommand, SubProjectDto>
{
  private readonly IProjectRepository _projects;
  private readonly ICurrentUserService _currentUser;

  public UpdateSubProjectInstructionCommandHandler(IProjectRepository projects, ICurrentUserService currentUser)
  {
    _projects = projects;
    _currentUser = currentUser;
  }

  public async Task<SubProjectDto> Handle(UpdateSubProjectInstructionCommand command, CancellationToken ct)
  {
    var subId = new SubProjectId(Guid.Parse(command.SubProjectId));
    var instructionId = new SubProjectInstructionId(Guid.Parse(command.InstructionId));

    var project = await _projects.GetBySubProjectIdAsync(subId, ct)
      ?? throw new DomainException($"SubProject '{command.SubProjectId}' not found.");

    CatalogWritePolicy.EnsureCanEdit(_currentUser, project.Id.Value);

    var sub = project.UpdateSubProjectInstruction(
      subId,
      instructionId,
      command.Request.Category,
      command.Request.Title,
      command.Request.Content,
      command.Request.Order);

    await _projects.UpdateAsync(project, ct);
    return sub.ToDto();
  }
}
