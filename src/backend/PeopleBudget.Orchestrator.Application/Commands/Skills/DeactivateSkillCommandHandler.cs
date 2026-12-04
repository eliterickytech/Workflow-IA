using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Skills;

public class DeactivateSkillCommandHandler : IRequestHandler<DeactivateSkillCommand, SkillDto>
{
  private readonly ISkillRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public DeactivateSkillCommandHandler(ISkillRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<SkillDto> Handle(DeactivateSkillCommand command, CancellationToken ct)
  {
    var skill = await _repository.GetByIdAsync(new SkillId(Guid.Parse(command.Id)), ct)
      ?? throw new SkillNotFoundException($"Skill '{command.Id}' not found.");

    CatalogWritePolicy.EnsureCanEdit(_currentUser, skill.ProjectId);

    skill.Deactivate();
    await _repository.UpdateAsync(skill, ct);
    return skill.ToDto();
  }
}
