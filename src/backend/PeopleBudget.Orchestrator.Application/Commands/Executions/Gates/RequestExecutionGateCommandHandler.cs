using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions.Gates;

public class RequestExecutionGateCommandHandler
  : IRequestHandler<RequestExecutionGateCommand, ExecutionGateDto>
{
  private readonly IExecutionGateRepository _gates;
  private readonly IWorkflowExecutionRepository _executions;
  private readonly IGateNotifier _notifier;

  public RequestExecutionGateCommandHandler(
    IExecutionGateRepository gates,
    IWorkflowExecutionRepository executions,
    IGateNotifier notifier)
  {
    _gates = gates;
    _executions = executions;
    _notifier = notifier;
  }

  public async Task<ExecutionGateDto> Handle(RequestExecutionGateCommand cmd, CancellationToken ct)
  {
    var existing = await _gates.GetActiveAsync(cmd.ExecutionId, cmd.GateName, ct);
    if (existing != null) return existing.ToDto();

    var execution = await _executions.GetByIdAsync(cmd.ExecutionId, ct)
      ?? throw new DomainException($"Execution '{cmd.ExecutionId}' nao encontrada.");

    var currentStepOrder = execution.StepRuns
        .OrderBy(r => r.StartedAt)
        .LastOrDefault(r => r.EndedAt == null)?.StepOrder
      ?? execution.StepRuns
        .OrderBy(r => r.StartedAt)
        .LastOrDefault()?.StepOrder;

    var gate = ExecutionGate.Request(
      execution.Id,
      execution.ActivityId,
      cmd.GateName,
      cmd.Details,
      cmd.RequestedBy,
      currentStepOrder);

    await _gates.AddAsync(gate, ct);

    var dto = gate.ToDto();
    await _notifier.GatePendingAsync(dto, ct);
    return dto;
  }
}
