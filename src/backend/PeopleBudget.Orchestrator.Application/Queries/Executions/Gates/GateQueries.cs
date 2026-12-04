using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.Executions.Gates;

public record ListGatesByExecutionQuery(Guid ExecutionId) : IRequest<IReadOnlyList<ExecutionGateDto>>;
public record ListGatesByActivityQuery(Guid ActivityId) : IRequest<IReadOnlyList<ExecutionGateDto>>;
public record GetGateByIdQuery(Guid GateId) : IRequest<ExecutionGateDto?>;

public class ListGatesByExecutionQueryHandler
  : IRequestHandler<ListGatesByExecutionQuery, IReadOnlyList<ExecutionGateDto>>
{
  private readonly IExecutionGateRepository _gates;
  public ListGatesByExecutionQueryHandler(IExecutionGateRepository gates) => _gates = gates;

  public async Task<IReadOnlyList<ExecutionGateDto>> Handle(ListGatesByExecutionQuery q, CancellationToken ct)
  {
    var items = await _gates.ListByExecutionAsync(q.ExecutionId, ct);
    return items.Select(g => g.ToDto()).ToList();
  }
}

public class ListGatesByActivityQueryHandler
  : IRequestHandler<ListGatesByActivityQuery, IReadOnlyList<ExecutionGateDto>>
{
  private readonly IExecutionGateRepository _gates;
  public ListGatesByActivityQueryHandler(IExecutionGateRepository gates) => _gates = gates;

  public async Task<IReadOnlyList<ExecutionGateDto>> Handle(ListGatesByActivityQuery q, CancellationToken ct)
  {
    var items = await _gates.ListByActivityAsync(q.ActivityId, ct);
    return items.Select(g => g.ToDto()).ToList();
  }
}

public class GetGateByIdQueryHandler : IRequestHandler<GetGateByIdQuery, ExecutionGateDto?>
{
  private readonly IExecutionGateRepository _gates;
  public GetGateByIdQueryHandler(IExecutionGateRepository gates) => _gates = gates;

  public async Task<ExecutionGateDto?> Handle(GetGateByIdQuery q, CancellationToken ct)
  {
    var g = await _gates.GetByIdAsync(q.GateId, ct);
    return g?.ToDto();
  }
}
