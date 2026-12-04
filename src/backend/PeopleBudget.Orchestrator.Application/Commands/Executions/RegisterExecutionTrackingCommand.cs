using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions;

/// <summary>Sinaliza tentativa de iniciar atividade em projeto onde o user
/// nao tem role gate-ativa. O controller traduz para HTTP 403.</summary>
public class UserNotAuthorizedForProjectException : Exception
{
  public UserNotAuthorizedForProjectException(string projectName)
    : base($"User does not have permission to start activities on project '{projectName}'.") { }
}

public class ActivityNotFoundException : Exception
{
  public ActivityNotFoundException(string activityId)
    : base($"Activity '{activityId}' not found.") { }
}

/// <summary>
/// Cria uma execucao "apenas-tracking" disparada pelo hook Python
/// `track_activity.py start-activity --activity-id <Guid>`. NAO invoca o MAF
/// orchestrator — registra ciclo de vida de uma atividade conduzida no Claude
/// Code / Codex / Copilot.
///
/// Resolve a Activity a partir do ActivityId e popula tudo derivado:
///   - workflowId / workflowName  (de Activity.WorkflowId)
///   - projectId  / projectName   (de Activity.ProjectId)
///   - activityName               ("Code - Title")
///
/// Gate de autorizacao (multitenant): backend valida que o ator tem um vinculo
/// ATIVO no projeto pai da Activity (User.projects[]). Sem isso -> 403.
/// </summary>
public record RegisterExecutionTrackingCommand(
  Guid ActivityId,
  DateTime? StartedAt = null,
  string? ActorUserId = null,
  string? ActorEmail = null) : IRequest<ExecutionDto>;
