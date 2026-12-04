using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.PromptTemplate;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.PromptTemplates;

public class CreatePromptTemplateCommandHandler : IRequestHandler<CreatePromptTemplateCommand, PromptTemplateDto>
{
  private readonly IPromptTemplateRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public CreatePromptTemplateCommandHandler(IPromptTemplateRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<PromptTemplateDto> Handle(CreatePromptTemplateCommand command, CancellationToken ct)
  {
    var req = command.Request;
    var targetProjectId = AgentBlockPolicy.ResolveTargetProjectId(_currentUser, requestedProjectId: null);

    var template = PromptTemplate.Create(
      req.Name,
      req.Content,
      command.CreatedBy,
      req.DisplayName,
      req.GroupBy,
      req.Description,
      req.Tooltip,
      req.Version);

    if (targetProjectId is not null)
      template.AssignProject(targetProjectId, command.CreatedBy);

    await _repository.AddAsync(template, ct);
    return template.ToDto();
  }
}
