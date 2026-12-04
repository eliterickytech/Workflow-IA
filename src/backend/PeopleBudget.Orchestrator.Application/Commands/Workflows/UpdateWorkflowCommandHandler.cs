using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Workflows;

public class UpdateWorkflowCommandHandler : IRequestHandler<UpdateWorkflowCommand, WorkflowDto>
{
  private readonly IWorkflowRepository _repository;
  private readonly Interfaces.Bootstrap.IBootstrapDocumentService? _bootstrap;

  public UpdateWorkflowCommandHandler(
    IWorkflowRepository repository,
    Interfaces.Bootstrap.IBootstrapDocumentService? bootstrap = null)
  {
    _repository = repository;
    _bootstrap = bootstrap;
  }

  public async Task<WorkflowDto> Handle(UpdateWorkflowCommand command, CancellationToken ct)
  {
    var workflow = await _repository.GetByIdAsync(new WorkflowId(Guid.Parse(command.Id)), ct)
      ?? throw new WorkflowNotFoundException($"Workflow '{command.Id}' not found.");

    workflow.Update(
      command.Request.Name,
      command.Request.Description,
      command.Request.UseRAG,
      command.Request.EnableCheckpoints,
      command.Request.ParallelFanOut);

    await _repository.UpdateAsync(workflow, ct);
    if (_bootstrap is not null)
      await _bootstrap.RefreshAffectedAsync(workflow.ProjectId, Guid.Empty, ct);
    return workflow.ToDto();
  }
}
