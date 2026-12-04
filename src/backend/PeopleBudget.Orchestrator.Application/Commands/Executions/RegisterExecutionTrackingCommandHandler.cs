using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Application.Services;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions;

public class RegisterExecutionTrackingCommandHandler
  : IRequestHandler<RegisterExecutionTrackingCommand, ExecutionDto>
{
  private readonly IWorkflowExecutionRepository _repository;
  private readonly IActivityRepository _activityRepository;
  private readonly IProjectRepository _projectRepository;
  private readonly IUserRepository _userRepository;
  private readonly IWorkflowRepository _workflowRepository;
  private readonly IAuditLogService _auditLog;
  private readonly Interfaces.Execution.IExecutionChecklistService? _checklist;

  public RegisterExecutionTrackingCommandHandler(
    IWorkflowExecutionRepository repository,
    IActivityRepository activityRepository,
    IProjectRepository projectRepository,
    IUserRepository userRepository,
    IWorkflowRepository workflowRepository,
    IAuditLogService auditLog,
    Interfaces.Execution.IExecutionChecklistService? checklist = null)
  {
    _checklist = checklist;
    _repository = repository;
    _activityRepository = activityRepository;
    _projectRepository = projectRepository;
    _userRepository = userRepository;
    _workflowRepository = workflowRepository;
    _auditLog = auditLog;
  }

  public async Task<ExecutionDto> Handle(
    RegisterExecutionTrackingCommand command, CancellationToken ct)
  {
    if (command.ActivityId == Guid.Empty)
      throw new ArgumentException("ActivityId is required.", nameof(command.ActivityId));

    var activity = await _activityRepository.GetByIdAsync(new ActivityId(command.ActivityId), ct);
    if (activity == null)
      throw new ActivityNotFoundException(command.ActivityId.ToString());

    var project = await _projectRepository.GetByIdAsync(new ProjectId(activity.ProjectId), ct);
    if (project == null)
    {
      var all = await _projectRepository.GetAllAsync(ct);
      project = all.FirstOrDefault(p => p.Id.Value == activity.ProjectId);
    }
    var projectId = activity.ProjectId;
    var projectName = project?.Name;

    if (Guid.TryParse(command.ActorUserId, out var actorGuid))
    {
      var actor = await _userRepository.GetByIdAsync(new UserId(actorGuid), ct);
      var membership = actor?.MembershipByProject(new ProjectId(projectId));
      if (membership is null || !membership.IsActive)
        throw new UserNotAuthorizedForProjectException(projectName ?? projectId.ToString());
    }

    var workflow = await _workflowRepository.GetByIdAsync(activity.WorkflowId, ct);
    if (workflow == null)
    {
      var allWf = await _workflowRepository.FindAsync(
        new PeopleBudget.Orchestrator.Domain.Specifications.ActiveWorkflowSpecification(), ct);
      workflow = allWf.FirstOrDefault(w => w.Id.Value == activity.WorkflowId.Value);
    }
    var workflowName = workflow?.Name ?? "unknown";
    var activityName = $"{activity.Code} - {activity.Title}";

    var execution = WorkflowExecution.RegisterTracking(
      activity.WorkflowId,
      activity.Id.Value,
      activityName,
      workflowName,
      command.StartedAt,
      ownerUserId: command.ActorUserId,
      ownerEmail: command.ActorEmail,
      projectId: projectId,
      projectName: projectName);

    if (workflow != null)
      execution.SnapshotPlan(workflow.Steps);

    await _repository.AddAsync(execution, ct);

    ActivityExecutionProjection.Apply(activity, execution);
    await _activityRepository.UpdateAsync(activity, ct);
    await EnsureChecklistAsync(execution.Id, ct);

    var (actorId, actorEmail) = WorkflowAuditActor.Resolve(command.ActorUserId, command.ActorEmail);
    await _auditLog.RecordAsync(
      action: AuditAction.WorkflowActivityStarted,
      actorUserId: actorId,
      actorEmail: actorEmail,
      details: new Dictionary<string, string>
      {
        ["activityId"] = activity.Id.Value.ToString(),
        ["activityCode"] = activity.Code,
        ["workflow"] = workflowName,
        ["executionId"] = execution.Id.ToString(),
      },
      ct: ct);

    return execution.ToDto();
  }

  /// <summary>Monta o checklist obrigatorio no inicio do tracking. Falha (tracker fora, por exemplo)
  /// nao impede o inicio: o checklist e montado na proxima consulta da tela ou do agente.</summary>
  private async Task EnsureChecklistAsync(Guid executionId, CancellationToken ct)
  {
    if (_checklist is null) return;
    try
    {
      await _checklist.EnsureAsync(executionId, ct);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      return;
    }
  }
}
