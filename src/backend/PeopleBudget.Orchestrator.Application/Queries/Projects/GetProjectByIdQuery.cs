using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Projects;

public record GetProjectByIdQuery(string Id) : IRequest<ProjectDto>;

public class GetProjectByIdQueryHandler : IRequestHandler<GetProjectByIdQuery, ProjectDto>
{
  private readonly IProjectRepository _repository;

  public GetProjectByIdQueryHandler(IProjectRepository repository)
  {
    _repository = repository;
  }

  public async Task<ProjectDto> Handle(GetProjectByIdQuery query, CancellationToken ct)
  {
    var project = await _repository.GetByIdAsync(new ProjectId(Guid.Parse(query.Id)), ct)
      ?? throw new DomainException($"Project '{query.Id}' not found.");

    return project.ToDto();
  }
}
