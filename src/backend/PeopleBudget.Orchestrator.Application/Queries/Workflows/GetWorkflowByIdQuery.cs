using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Workflows;

public record GetWorkflowByIdQuery(string Id) : IRequest<WorkflowDto>;

public class GetWorkflowByIdQueryHandler : IRequestHandler<GetWorkflowByIdQuery, WorkflowDto>
{
  private readonly IWorkflowRepository _repository;

  public GetWorkflowByIdQueryHandler(IWorkflowRepository repository)
  {
    _repository = repository;
  }

  public async Task<WorkflowDto> Handle(GetWorkflowByIdQuery query, CancellationToken ct)
  {
    var wfId = new WorkflowId(Guid.Parse(query.Id));
    var workflow = await _repository.GetByIdAsync(wfId, ct)
      ?? throw new WorkflowNotFoundException($"Workflow '{query.Id}' not found.");

    return workflow.ToDto();
  }
}
