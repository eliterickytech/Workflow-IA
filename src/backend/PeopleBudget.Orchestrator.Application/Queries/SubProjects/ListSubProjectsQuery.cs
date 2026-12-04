using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.SubProjects;

public record ListSubProjectsQuery(string? ProjectId = null) : IRequest<IReadOnlyList<SubProjectDto>>;

public class ListSubProjectsQueryHandler : IRequestHandler<ListSubProjectsQuery, IReadOnlyList<SubProjectDto>>
{
  private readonly ISubProjectRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public ListSubProjectsQueryHandler(ISubProjectRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<IReadOnlyList<SubProjectDto>> Handle(ListSubProjectsQuery query, CancellationToken ct)
  {
    var requested = Guid.TryParse(query.ProjectId, out var rp) ? rp : (Guid?)null;
    var scope = await _currentUser.GetProjectScopeAsync(requested, ct);

    var all = await _repository.GetAllAsync(ct);
    var subProjects = scope.AllProjects
      ? all
      : all.Where(s => s.ProjectId is { } pid && scope.Allows(pid.Value)).ToList();

    return subProjects
      .Select(s => s.ToDto() with { CanEdit = CatalogWritePolicy.CanEdit(_currentUser, s.ProjectId?.Value) })
      .ToList();
  }
}
