using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.Executions;

public record GetExecutionQuery(string Id) : IRequest<ExecutionDto>;

public class GetExecutionQueryHandler
  : IRequestHandler<GetExecutionQuery, ExecutionDto>
{
  private readonly IWorkflowExecutionRepository _repository;

  public GetExecutionQueryHandler(IWorkflowExecutionRepository repository)
  {
    _repository = repository;
  }

  public async Task<ExecutionDto> Handle(GetExecutionQuery query, CancellationToken ct)
  {
    var id = Guid.Parse(query.Id);
    var execution = await _repository.GetByIdAsync(id, ct)
      ?? throw new DomainException($"Execution '{query.Id}' not found.");

    return execution.ToDto();
  }
}
