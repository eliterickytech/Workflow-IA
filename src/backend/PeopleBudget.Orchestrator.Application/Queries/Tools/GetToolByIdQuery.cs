using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Tools;

public record GetToolByIdQuery(string Id) : IRequest<ToolDto>;

public class GetToolByIdQueryHandler : IRequestHandler<GetToolByIdQuery, ToolDto>
{
  private readonly IToolRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public GetToolByIdQueryHandler(IToolRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<ToolDto> Handle(GetToolByIdQuery query, CancellationToken ct)
  {
    var id = new ToolId(Guid.Parse(query.Id));
    var tool = await _repository.GetByIdAsync(id, ct)
      ?? throw new ToolNotFoundException($"Tool '{query.Id}' not found.");

    return tool.ToDto() with { CanEdit = CatalogWritePolicy.CanEdit(_currentUser, tool.ProjectId) };
  }
}
