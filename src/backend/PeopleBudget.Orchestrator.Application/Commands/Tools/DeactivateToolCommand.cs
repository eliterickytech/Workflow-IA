using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Tools;

public record DeactivateToolCommand(string Id, Guid UpdatedBy) : IRequest<Unit>;

public class DeactivateToolCommandHandler : IRequestHandler<DeactivateToolCommand, Unit>
{
  private readonly IToolRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public DeactivateToolCommandHandler(IToolRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<Unit> Handle(DeactivateToolCommand command, CancellationToken ct)
  {
    var id = new ToolId(Guid.Parse(command.Id));
    var tool = await _repository.GetByIdAsync(id, ct)
      ?? throw new ToolNotFoundException($"Tool '{command.Id}' not found.");

    CatalogWritePolicy.EnsureCanEdit(_currentUser, tool.ProjectId);

    tool.Deactivate(command.UpdatedBy);
    await _repository.UpdateAsync(tool, ct);
    return Unit.Value;
  }
}
