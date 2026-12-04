using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Activities;

public class UpdateActivitySubProjectsCommandHandler
  : IRequestHandler<UpdateActivitySubProjectsCommand, ActivityDto>
{
  private readonly IActivityRepository _activities;
  private readonly ISubProjectRepository _subProjects;
  private readonly IProjectRepository _projects;
  private readonly ICurrentUserService _currentUser;

  public UpdateActivitySubProjectsCommandHandler(
    IActivityRepository activities,
    ISubProjectRepository subProjects,
    IProjectRepository projects,
    ICurrentUserService currentUser)
  {
    _activities = activities;
    _subProjects = subProjects;
    _projects = projects;
    _currentUser = currentUser;
  }

  public async Task<ActivityDto> Handle(UpdateActivitySubProjectsCommand cmd, CancellationToken ct)
  {
    if (!Guid.TryParse(cmd.ActivityId, out var actGuid))
      throw new DomainException($"ActivityId invalido: '{cmd.ActivityId}'.");

    var activity = await _activities.GetByIdAsync(new ActivityId(actGuid), ct)
      ?? throw new DomainException($"Activity '{cmd.ActivityId}' nao encontrada.");

    ActivitySquadAccessPolicy.EnsureCanAccess(activity, await _currentUser.GetSquadScopeAsync(ct));

    var resolved = new List<Guid>();
    foreach (var s in cmd.SubProjectIds ?? new List<string>())
    {
      if (!Guid.TryParse(s, out var g))
        throw new DomainException($"SubProjectId invalido: '{s}'.");
      var sp = await _subProjects.GetByIdAsync(new SubProjectId(g), ct);
      if (sp == null)
      {
        var allLookup = await _subProjects.GetAllAsync(ct);
        sp = allLookup.FirstOrDefault(x => x.Id.Value == g);
      }
      if (sp == null)
        throw new DomainException($"SubProject '{s}' nao encontrado.");
      resolved.Add(sp.Id.Value);
    }

    var project = await _projects.GetByIdAsync(new ProjectId(activity.ProjectId), ct);
    if (project == null)
    {
      var allP = await _projects.GetAllAsync(ct);
      project = allP.FirstOrDefault(p => p.Id.Value == activity.ProjectId);
    }

    if (project != null)
    {
      var projectSubProjectIds = project.SubProjects.Select(sp => sp.Id.Value).ToHashSet();
      var foreignSubProjects = resolved.Where(g => !projectSubProjectIds.Contains(g)).ToList();
      if (foreignSubProjects.Count > 0)
        throw new DomainException(
          $"SubProjects nao pertencem ao projeto '{project.Name}': {string.Join(", ", foreignSubProjects)}.");
    }

    activity.SetSubProjects(resolved, cmd.UpdatedBy);
    await _activities.UpdateAsync(activity, ct);

    var allSp = await _subProjects.GetAllAsync(ct);
    var spById = allSp.ToDictionary(s => s.Id.Value, s => s.Name);
    var subNames = activity.SubProjectIds
      .Select(g => spById.TryGetValue(g, out var n) ? n : null)
      .Where(n => !string.IsNullOrEmpty(n))
      .Select(n => n!)
      .ToList();

    return new ActivityDto(
      activity.Id.Value.ToString(),
      activity.Code,
      activity.Title,
      activity.Description,
      activity.Sprint,
      activity.WorkflowId.Value.ToString(),
      null,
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
      activity.SquadId?.ToString());
  }
}
