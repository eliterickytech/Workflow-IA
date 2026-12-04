using PeopleBudget.Orchestrator.Application.Interfaces.Activities;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <inheritdoc />
public sealed class ActivityImpactSync : IActivityImpactSync
{
  private readonly IActivityRepository _activities;
  private readonly ISubProjectRepository _subProjects;

  public ActivityImpactSync(IActivityRepository activities, ISubProjectRepository subProjects)
  {
    _activities = activities;
    _subProjects = subProjects;
  }

  /// <inheritdoc />
  public async Task<IReadOnlyCollection<string>> ApplyAsync(
    Guid? activityId,
    IReadOnlyCollection<string> subProjectNames,
    Guid updatedBy,
    CancellationToken ct = default)
  {
    if (!activityId.HasValue || subProjectNames is null || subProjectNames.Count == 0)
      return Array.Empty<string>();

    var activity = await _activities.GetByIdAsync(new ActivityId(activityId.Value), ct);
    if (activity is null)
      return Array.Empty<string>();

    var known = await _subProjects.GetAllAsync(ct);

    var matched = known
      .Where(subProject => subProjectNames.Any(declared =>
        string.Equals(declared, subProject.Name, StringComparison.OrdinalIgnoreCase)
        || string.Equals(declared, subProject.DisplayName, StringComparison.OrdinalIgnoreCase)))
      .DistinctBy(subProject => subProject.Id.Value)
      .ToList();

    if (matched.Count == 0)
      return Array.Empty<string>();

    var alreadyDeclared = activity.SubProjectIds.ToHashSet();
    var resulting = alreadyDeclared.Union(matched.Select(subProject => subProject.Id.Value)).ToList();

    if (resulting.Count != alreadyDeclared.Count)
    {
      activity.SetSubProjects(resulting, updatedBy);
      await _activities.UpdateAsync(activity, ct);
    }

    return matched.Select(subProject => subProject.Name).ToList();
  }
}
