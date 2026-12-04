using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.SubProjects;

public class SetSubProjectStackKeyCommandHandler : IRequestHandler<SetSubProjectStackKeyCommand, SubProjectDto>
{
  private readonly IProjectRepository _projects;

  public SetSubProjectStackKeyCommandHandler(IProjectRepository projects)
  {
    _projects = projects;
  }

  public async Task<SubProjectDto> Handle(SetSubProjectStackKeyCommand command, CancellationToken ct)
  {
    var subId = new SubProjectId(Guid.Parse(command.SubProjectId));

    var project = await _projects.GetBySubProjectIdAsync(subId, ct)
      ?? throw new DomainException($"SubProject '{command.SubProjectId}' not found.");

    var sub = project.SetSubProjectStackKey(subId, command.Request.StackKey);

    await _projects.UpdateAsync(project, ct);
    return sub.ToDto();
  }
}
