using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Projects;

public class UpdateProjectCommandHandler : IRequestHandler<UpdateProjectCommand, ProjectDto>
{
  private readonly IProjectRepository _repository;

  public UpdateProjectCommandHandler(IProjectRepository repository)
  {
    _repository = repository;
  }

  public async Task<ProjectDto> Handle(UpdateProjectCommand command, CancellationToken ct)
  {
    var project = await _repository.GetByIdAsync(new ProjectId(Guid.Parse(command.Id)), ct)
      ?? throw new DomainException($"Project '{command.Id}' not found.");

    project.Update(
      command.Request.Name,
      command.Request.Description,
      command.ActorUserId);

    if (command.Request.Tracker is not null || command.Request.Repository is not null)
    {
      project.SetCapabilities(
        command.Request.Tracker is null ? project.Tracker : ProjectCapabilityParser.ParseTracker(command.Request.Tracker),
        command.Request.Repository is null ? project.Repository : ProjectCapabilityParser.ParseRepository(command.Request.Repository),
        command.ActorUserId);
    }

    await _repository.UpdateAsync(project, ct);
    return project.ToDto();
  }
}

/// <summary>Traduz o nome do provedor vindo da API para o enum (RIC-281). Texto vazio = limpar;
/// nome desconhecido e erro visivel, nao silencio.</summary>
public static class ProjectCapabilityParser
{
  public static ETrackerProvider? ParseTracker(string? value)
    => string.IsNullOrWhiteSpace(value)
      ? null
      : Enum.TryParse<ETrackerProvider>(value.Trim(), ignoreCase: true, out var parsed)
        ? parsed
        : throw new DomainException($"Rastreador desconhecido: '{value}'. Valores: {string.Join(", ", Enum.GetNames<ETrackerProvider>())}.");

  public static ERepositoryProvider? ParseRepository(string? value)
    => string.IsNullOrWhiteSpace(value)
      ? null
      : Enum.TryParse<ERepositoryProvider>(value.Trim(), ignoreCase: true, out var parsed)
        ? parsed
        : throw new DomainException($"Provedor de repositorio desconhecido: '{value}'. Valores: {string.Join(", ", Enum.GetNames<ERepositoryProvider>())}.");
}
