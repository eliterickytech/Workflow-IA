using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Workflows;

public class DeactivateWorkflowCommandHandler : IRequestHandler<DeactivateWorkflowCommand, WorkflowDto>
{
  private readonly IWorkflowRepository _repository;
  private readonly Interfaces.Bootstrap.IBootstrapDocumentService? _bootstrap;

  public DeactivateWorkflowCommandHandler(
    IWorkflowRepository repository,
    Interfaces.Bootstrap.IBootstrapDocumentService? bootstrap = null)
  {
    _repository = repository;
    _bootstrap = bootstrap;
  }

  public async Task<WorkflowDto> Handle(DeactivateWorkflowCommand command, CancellationToken ct)
  {
    var workflow = await _repository.GetByIdAsync(new WorkflowId(Guid.Parse(command.Id)), ct)
      ?? throw new WorkflowNotFoundException($"Workflow '{command.Id}' not found.");

    workflow.Deactivate();
    await _repository.UpdateAsync(workflow, ct);
    if (_bootstrap is not null)
      await _bootstrap.RefreshAffectedAsync(workflow.ProjectId, Guid.Empty, ct);
    return workflow.ToDto();
  }
}
