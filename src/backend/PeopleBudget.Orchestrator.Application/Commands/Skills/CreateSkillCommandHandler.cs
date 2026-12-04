using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Skills;

public class CreateSkillCommandHandler : IRequestHandler<CreateSkillCommand, SkillDto>
{
  private readonly ISkillRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public CreateSkillCommandHandler(ISkillRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<SkillDto> Handle(CreateSkillCommand command, CancellationToken ct)
  {
    var req = command.Request;
    SkillMcpSourcePolicy.EnsureResolvesMcpFromCatalog(req.Content);

    var targetProjectId = AgentBlockPolicy.ResolveTargetProjectId(_currentUser, req.ProjectId);

    var skill = Skill.Create(
      req.Name,
      req.Description,
      req.Category,
      command.ActorUserId,
      req.Content,
      req.DisplayName);

    if (req.Requires is not null)
      skill.ReplaceRequires(req.Requires);

    if (targetProjectId is not null)
      skill.AssignProject(targetProjectId);

    if (req.Parameters is { Count: > 0 })
    {
      foreach (var p in req.Parameters)
        skill.AddParameter(p.Name, p.Type, p.Required, p.DefaultValue, p.Description);
    }

    if (req.Attachments is { Count: > 0 })
      skill.ReplaceAttachments(req.Attachments.Select(a => new SkillAttachment(a.Path, a.Content)));

    await _repository.AddAsync(skill, ct);
    return skill.ToDto();
  }
}
