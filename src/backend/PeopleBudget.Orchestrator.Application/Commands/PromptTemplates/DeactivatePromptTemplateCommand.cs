using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.PromptTemplates;

public record DeactivatePromptTemplateCommand(string Id, Guid UpdatedBy) : IRequest<Unit>;

public class DeactivatePromptTemplateCommandHandler : IRequestHandler<DeactivatePromptTemplateCommand, Unit>
{
  private readonly IPromptTemplateRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public DeactivatePromptTemplateCommandHandler(IPromptTemplateRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<Unit> Handle(DeactivatePromptTemplateCommand command, CancellationToken ct)
  {
    var id = new PromptTemplateId(Guid.Parse(command.Id));
    var template = await _repository.GetByIdAsync(id, ct)
      ?? throw new PromptTemplateNotFoundException($"Prompt template '{command.Id}' not found.");

    CatalogWritePolicy.EnsureCanEdit(_currentUser, template.ProjectId);

    template.Deactivate(command.UpdatedBy);
    await _repository.UpdateAsync(template, ct);
    return Unit.Value;
  }
}
