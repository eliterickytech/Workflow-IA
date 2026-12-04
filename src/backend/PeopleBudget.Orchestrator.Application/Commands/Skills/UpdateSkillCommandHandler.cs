using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Skills;

public class UpdateSkillCommandHandler : IRequestHandler<UpdateSkillCommand, SkillDto>
{
  private readonly ISkillRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public UpdateSkillCommandHandler(ISkillRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<SkillDto> Handle(UpdateSkillCommand command, CancellationToken ct)
  {
    var skill = await _repository.GetByIdAsync(new SkillId(Guid.Parse(command.Id)), ct)
      ?? throw new SkillNotFoundException($"Skill '{command.Id}' not found.");

    CatalogWritePolicy.EnsureCanEdit(_currentUser, skill.ProjectId);
    SkillMcpSourcePolicy.EnsureResolvesMcpFromCatalog(command.Request.Content);

    skill.Update(
      command.Request.Name,
      command.Request.DisplayName,
      command.Request.Description,
      command.Request.Category,
      command.Request.Content,
      command.Request.IsActive);

    if (command.Request.Requires is not null)
      skill.ReplaceRequires(command.Request.Requires);

    if (command.Request.Parameters is not null)
    {
      skill.ReplaceParameters(command.Request.Parameters
        .Select(p => new SkillParameter(p.Name, p.Type, p.Required, p.DefaultValue, p.Description)));
    }

    if (command.Request.Attachments is not null)
      skill.ReplaceAttachments(command.Request.Attachments.Select(a => new SkillAttachment(a.Path, a.Content)));

    if (command.Request.ReassignProject)
    {
      if (!_currentUser.IsGlobalAdmin)
        throw new SharedCatalogForbiddenException(
          "Apenas o Administrador Global pode mover uma skill entre o catalogo compartilhado e um projeto.");
      skill.AssignProject(command.Request.ProjectId);
    }

    await _repository.UpdateAsync(skill, ct);
    return skill.ToDto();
  }
}
