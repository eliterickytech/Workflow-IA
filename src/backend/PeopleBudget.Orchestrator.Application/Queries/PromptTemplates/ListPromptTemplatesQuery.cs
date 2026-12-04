using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.PromptTemplates;

public record ListPromptTemplatesQuery(Guid? ProjectId = null) : IRequest<IReadOnlyList<PromptTemplateDto>>;

public class ListPromptTemplatesQueryHandler : IRequestHandler<ListPromptTemplatesQuery, IReadOnlyList<PromptTemplateDto>>
{
  private readonly IPromptTemplateRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public ListPromptTemplatesQueryHandler(IPromptTemplateRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<IReadOnlyList<PromptTemplateDto>> Handle(ListPromptTemplatesQuery query, CancellationToken ct)
  {
    var templates = await _repository.ListActiveAsync(ct);
    var scope = await _currentUser.GetProjectScopeAsync(query.ProjectId, ct);
    return templates.ApplyScope(scope)
      .Where(t => SharedPromptTemplatePolicy.CanView(_currentUser, t.ProjectId))
      .Select(t => t.ToDto() with { CanEdit = CatalogWritePolicy.CanEdit(_currentUser, t.ProjectId) })
      .ToList();
  }
}
