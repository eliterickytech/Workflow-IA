using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.Projects;

public record ListProjectsQuery() : IRequest<IReadOnlyList<ProjectDto>>;

public class ListProjectsQueryHandler : IRequestHandler<ListProjectsQuery, IReadOnlyList<ProjectDto>>
{
  private readonly IProjectRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public ListProjectsQueryHandler(IProjectRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<IReadOnlyList<ProjectDto>> Handle(ListProjectsQuery query, CancellationToken ct)
  {
    var projects = await _repository.GetAllAsync(ct);

    if (!_currentUser.IsGlobalAdmin)
    {
      var accessible = (await _currentUser.GetAccessibleProjectIdsAsync(ct)).ToHashSet();
      projects = projects.Where(p => accessible.Contains(p.Id.Value)).ToList();
    }

    return projects.Select(p => p.ToDto()).ToList();
  }
}
