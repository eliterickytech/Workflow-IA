using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Activities;

public record GetActivityByIdQuery(string Id) : IRequest<ActivityDto>;

public class GetActivityByIdQueryHandler : IRequestHandler<GetActivityByIdQuery, ActivityDto>
{
  private readonly IActivityRepository _activities;
  private readonly IProjectRepository _projects;
  private readonly ISubProjectRepository _subProjects;
  private readonly IWorkflowRepository _workflows;
  private readonly ICurrentUserService _currentUser;
  private readonly IWorkflowExecutionRepository _executions;

  public GetActivityByIdQueryHandler(
    IActivityRepository activities,
    IProjectRepository projects,
    ISubProjectRepository subProjects,
    IWorkflowRepository workflows,
    ICurrentUserService currentUser,
    IWorkflowExecutionRepository executions)
  {
    _executions = executions;
    _activities = activities;
    _projects = projects;
    _subProjects = subProjects;
    _workflows = workflows;
    _currentUser = currentUser;
  }

  public async Task<ActivityDto> Handle(GetActivityByIdQuery query, CancellationToken ct)
  {
    if (!Guid.TryParse(query.Id, out var actGuid))
      throw new DomainException($"ActivityId invalido: '{query.Id}'.");

    var activity = await _activities.GetByIdAsync(new ActivityId(actGuid), ct)
      ?? throw new DomainException($"Activity '{query.Id}' nao encontrada.");

    ActivitySquadAccessPolicy.EnsureCanAccess(activity, await _currentUser.GetSquadScopeAsync(ct));

    var project = await _projects.GetByIdAsync(new ProjectId(activity.ProjectId), ct);
    if (project == null)
    {
      var allP = await _projects.GetAllAsync(ct);
      project = allP.FirstOrDefault(p => p.Id.Value == activity.ProjectId);
    }
    var workflow = await _workflows.GetByIdAsync(activity.WorkflowId, ct);
    if (workflow == null)
    {
      var allW = await _workflows.FindAsync(new ActiveWorkflowSpecification(), ct);
      workflow = allW.FirstOrDefault(w => w.Id.Value == activity.WorkflowId.Value);
    }

    var allSp = await _subProjects.GetAllAsync(ct);
    var spById = allSp.ToDictionary(s => s.Id.Value, s => s.Name);
    var subNames = activity.SubProjectIds
      .Select(g => spById.TryGetValue(g, out var n) ? n : null)
      .Where(n => !string.IsNullOrEmpty(n))
      .Select(n => n!)
      .ToList();

    var usage = await _executions.GetUsageByActivitiesAsync([activity.Id.Value], ct);

    return new ActivityDto(
      activity.Id.Value.ToString(),
      activity.Code,
      activity.Title,
      activity.Description,
      activity.Sprint,
      activity.WorkflowId.Value.ToString(),
      workflow?.Name,
      activity.ProjectId.ToString(),
      project?.Name,
      activity.SubProjectIds.Select(g => g.ToString()).ToList(),
      subNames.Count > 0 ? subNames : null,
      activity.IsActive,
      activity.CreatedAt,
      activity.CreatedBy.ToString(),
      activity.UpdatedAt,
      activity.UpdatedBy?.ToString(),
      activity.LastExecutionId?.ToString(),
      ExecutionStatusCatalog.GetEnumNameOrNull(activity.LastExecutionStatusId),
      activity.LastExecutionStatusId?.ToString(),
      activity.LastExecutionStartedAt,
      activity.LastExecutionCompletedAt,
      activity.LastExecutedBy?.ToString(),
      null, null,
      activity.Estimate,
      activity.UserId?.ToString(),
      activity.SquadId?.ToString())
      .WithUsage(usage.GetValueOrDefault(activity.Id.Value));
  }
}
