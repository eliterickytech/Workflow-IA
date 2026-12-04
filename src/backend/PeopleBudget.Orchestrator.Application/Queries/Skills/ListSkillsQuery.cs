using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;

namespace PeopleBudget.Orchestrator.Application.Queries.Skills;

public record ListSkillsQuery(string? Category = null, Guid? ProjectId = null) : IRequest<IReadOnlyList<SkillDto>>;

public class ListSkillsQueryHandler : IRequestHandler<ListSkillsQuery, IReadOnlyList<SkillDto>>
{
  private readonly ISkillRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public ListSkillsQueryHandler(ISkillRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<IReadOnlyList<SkillDto>> Handle(ListSkillsQuery query, CancellationToken ct)
  {
    ISpecification<Domain.Aggregates.Skill.Skill> spec;

    if (!string.IsNullOrEmpty(query.Category)
        && Enum.TryParse<Domain.Enums.ESkillCategory>(query.Category, true, out var category))
    {
      spec = new SkillByCategorySpecification(category);
    }
    else
    {
      spec = new ActiveSkillSpecification();
    }

    var skills = await _repository.FindAsync(spec, ct);
    var scope = await _currentUser.GetProjectScopeAsync(query.ProjectId, ct);
    return skills.ApplyScope(scope)
      .Select(s => s.ToDto() with { CanEdit = CatalogWritePolicy.CanEdit(_currentUser, s.ProjectId) })
      .ToList();
  }
}
