using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.PromptTemplates;

public record UpdatePromptTemplateCommand(string Id, UpdatePromptTemplateRequest Request, Guid UpdatedBy)
  : IRequest<PromptTemplateDto>;

public class UpdatePromptTemplateCommandHandler : IRequestHandler<UpdatePromptTemplateCommand, PromptTemplateDto>
{
  private readonly IPromptTemplateRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public UpdatePromptTemplateCommandHandler(IPromptTemplateRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<PromptTemplateDto> Handle(UpdatePromptTemplateCommand command, CancellationToken ct)
  {
    var id = new PromptTemplateId(Guid.Parse(command.Id));
    var template = await _repository.GetByIdAsync(id, ct)
      ?? throw new PromptTemplateNotFoundException($"Prompt template '{command.Id}' not found.");

    CatalogWritePolicy.EnsureCanEdit(_currentUser, template.ProjectId);

    var req = command.Request;
    template.Update(
      req.Name,
      req.Content,
      command.UpdatedBy,
      req.DisplayName,
      req.GroupBy,
      req.Description,
      req.Tooltip,
      req.Version);

    await _repository.UpdateAsync(template, ct);
    return template.ToDto();
  }
}
