using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;

namespace PeopleBudget.Orchestrator.Application.Queries.Workflows;

public record ListWorkflowsQuery(string? Type = null, string? Context = null, Guid? ProjectId = null)
  : IRequest<IReadOnlyList<WorkflowDto>>;

public class ListWorkflowsQueryHandler
  : IRequestHandler<ListWorkflowsQuery, IReadOnlyList<WorkflowDto>>
{
  private readonly IWorkflowRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public ListWorkflowsQueryHandler(IWorkflowRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<IReadOnlyList<WorkflowDto>> Handle(ListWorkflowsQuery query, CancellationToken ct)
  {
    ISpecification<Domain.Aggregates.Workflow.Workflow> spec;

    var hasType = !string.IsNullOrEmpty(query.Type)
      && Enum.TryParse<Domain.Enums.EWorkflowType>(query.Type, true, out var wfType);
    var hasCtx = !string.IsNullOrEmpty(query.Context)
      && Enum.TryParse<Domain.Enums.EWorkflowContext>(query.Context, true, out var wfCtx);

    if (hasType && hasCtx)
    {
      var parsedType = Enum.Parse<Domain.Enums.EWorkflowType>(query.Type!, true);
      var parsedCtx = Enum.Parse<Domain.Enums.EWorkflowContext>(query.Context!, true);
      spec = new WorkflowByTypeAndContextSpecification(parsedType, parsedCtx);
    }
    else
    {
      spec = new ActiveWorkflowSpecification();
    }

    var workflows = await _repository.FindAsync(spec, ct);

    var scope = await _currentUser.GetProjectScopeAsync(query.ProjectId, ct);
    return workflows.ApplyScope(scope).Select(w => w.ToDto()).ToList();
  }
}
