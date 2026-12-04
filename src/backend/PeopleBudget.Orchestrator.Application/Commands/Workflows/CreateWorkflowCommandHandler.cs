using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Workflows;

public class CreateWorkflowCommandHandler : IRequestHandler<CreateWorkflowCommand, WorkflowDto>
{
  private readonly IWorkflowRepository _repository;
  private readonly Interfaces.Bootstrap.IBootstrapDocumentService? _bootstrap;

  public CreateWorkflowCommandHandler(
    IWorkflowRepository repository,
    Interfaces.Bootstrap.IBootstrapDocumentService? bootstrap = null)
  {
    _repository = repository;
    _bootstrap = bootstrap;
  }

  public async Task<WorkflowDto> Handle(CreateWorkflowCommand command, CancellationToken ct)
  {
    var req = command.Request;

    var workflow = Workflow.Create(
      req.Name,
      req.Description,
      req.Type,
      req.Context,
      command.ActorUserId,
      req.UseRAG,
      req.EnableCheckpoints,
      req.ParallelFanOut);

    if (!workflow.IsHarness) workflow.RequireHumanHandoffs();

    if (req.Steps is { Count: > 0 })
    {
      foreach (var step in req.Steps.OrderBy(s => s.Order))
      {
        var stepType = Enum.TryParse<EStepType>(step.StepType, ignoreCase: true, out var parsed)
          ? parsed
          : EStepType.Normal;

        workflow.AddStep(
          new AgentId(Guid.Parse(step.AgentId)),
          step.AgentName ?? string.Empty,
          step.Order,
          step.RequiresApproval,
          step.TimeoutMinutes,
          stepType,
          string.IsNullOrWhiteSpace(step.ConditionalField) ? null : step.ConditionalField.Trim(),
          step.MaxRetries,
          string.IsNullOrWhiteSpace(step.OutputArtifactPath) ? null : step.OutputArtifactPath.Trim());
      }
    }

    await _repository.AddAsync(workflow, ct);
    if (_bootstrap is not null)
      await _bootstrap.RefreshAffectedAsync(workflow.ProjectId, command.ActorUserId, ct);
    return workflow.ToDto();
  }
}
