using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.SubProjects;

public record GetSubProjectByIdQuery(string Id) : IRequest<SubProjectDto>;

public class GetSubProjectByIdQueryHandler : IRequestHandler<GetSubProjectByIdQuery, SubProjectDto>
{
  private readonly ISubProjectRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public GetSubProjectByIdQueryHandler(ISubProjectRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<SubProjectDto> Handle(GetSubProjectByIdQuery query, CancellationToken ct)
  {
    var subProject = await _repository.GetByIdAsync(new SubProjectId(Guid.Parse(query.Id)), ct)
      ?? throw new DomainException($"SubProject '{query.Id}' not found.");

    return subProject.ToDto() with
    {
      CanEdit = CatalogWritePolicy.CanEdit(_currentUser, subProject.ProjectId?.Value)
    };
  }
}
