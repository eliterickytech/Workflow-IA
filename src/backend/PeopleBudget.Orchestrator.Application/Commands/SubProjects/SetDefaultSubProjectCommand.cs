using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.SubProjects;

/// <summary>Elege o subprojeto PADRAO do projeto (RIC-218). O aggregate garante que
/// so um fique marcado e recusa eleger subprojeto inativo.</summary>
public record SetDefaultSubProjectCommand(string Id) : IRequest<SubProjectDto>;

public class SetDefaultSubProjectCommandHandler : IRequestHandler<SetDefaultSubProjectCommand, SubProjectDto>
{
  private readonly IProjectRepository _projects;

  public SetDefaultSubProjectCommandHandler(IProjectRepository projects)
  {
    _projects = projects;
  }

  public async Task<SubProjectDto> Handle(SetDefaultSubProjectCommand command, CancellationToken ct)
  {
    if (!Guid.TryParse(command.Id, out var id))
      throw new DomainException($"Id de subprojeto invalido: '{command.Id}'.");

    var subId = new SubProjectId(id);
    var project = await _projects.GetBySubProjectIdAsync(subId, ct)
      ?? throw new DomainException($"SubProject '{command.Id}' not found.");

    var sub = project.SetDefaultSubProject(subId);

    await _projects.UpdateAsync(project, ct);
    return sub.ToDto();
  }
}
