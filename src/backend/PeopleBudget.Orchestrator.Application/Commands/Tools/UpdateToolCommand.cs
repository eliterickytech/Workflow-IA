using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Tools;

public record UpdateToolCommand(string Id, UpdateToolRequest Request, Guid UpdatedBy) : IRequest<ToolDto>;

public class UpdateToolCommandHandler : IRequestHandler<UpdateToolCommand, ToolDto>
{
  private readonly IToolRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public UpdateToolCommandHandler(IToolRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<ToolDto> Handle(UpdateToolCommand command, CancellationToken ct)
  {
    var id = new ToolId(Guid.Parse(command.Id));
    var tool = await _repository.GetByIdAsync(id, ct)
      ?? throw new ToolNotFoundException($"Tool '{command.Id}' not found.");

    CatalogWritePolicy.EnsureCanEdit(_currentUser, tool.ProjectId);

    var req = command.Request;
    tool.Update(
      req.Name,
      command.UpdatedBy,
      req.DisplayName,
      req.Content,
      req.WhenToUse,
      req.Example);

    await _repository.UpdateAsync(tool, ct);
    return tool.ToDto();
  }
}
