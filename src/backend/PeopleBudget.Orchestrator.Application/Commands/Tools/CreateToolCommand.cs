using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Tool;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Tools;

public record CreateToolCommand(CreateToolRequest Request, Guid CreatedBy) : IRequest<ToolDto>;

public class CreateToolCommandHandler : IRequestHandler<CreateToolCommand, ToolDto>
{
  private readonly IToolRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public CreateToolCommandHandler(IToolRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<ToolDto> Handle(CreateToolCommand command, CancellationToken ct)
  {
    var req = command.Request;
    var targetProjectId = AgentBlockPolicy.ResolveTargetProjectId(_currentUser, requestedProjectId: null);

    var tool = Tool.Create(
      req.Name,
      command.CreatedBy,
      req.DisplayName,
      req.Content,
      req.WhenToUse,
      req.Example);

    if (targetProjectId is not null)
      tool.AssignProject(targetProjectId, command.CreatedBy);

    await _repository.AddAsync(tool, ct);
    return tool.ToDto();
  }
}
