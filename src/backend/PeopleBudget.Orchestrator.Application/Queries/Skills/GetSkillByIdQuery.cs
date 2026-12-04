using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Skills;

public record GetSkillByIdQuery(string Id) : IRequest<SkillDto>;

public class GetSkillByIdQueryHandler : IRequestHandler<GetSkillByIdQuery, SkillDto>
{
  private readonly ISkillRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public GetSkillByIdQueryHandler(ISkillRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<SkillDto> Handle(GetSkillByIdQuery query, CancellationToken ct)
  {
    var skillId = new SkillId(Guid.Parse(query.Id));
    var skill = await _repository.GetByIdAsync(skillId, ct)
      ?? throw new SkillNotFoundException($"Skill '{query.Id}' not found.");

    return skill.ToDto() with { CanEdit = CatalogWritePolicy.CanEdit(_currentUser, skill.ProjectId) };
  }
}
