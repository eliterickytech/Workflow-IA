using PeopleBudget.Orchestrator.Application.Interfaces.Activities;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <inheritdoc />
public sealed class ActivityExecutionSync : IActivityExecutionSync
{
  private readonly IActivityRepository _activities;

  public ActivityExecutionSync(IActivityRepository activities) => _activities = activities;

  /// <inheritdoc />
  public async Task SyncAsync(WorkflowExecution execution, CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(execution);

    if (!execution.ActivityId.HasValue) return;

    var activity = await _activities.GetByIdAsync(new ActivityId(execution.ActivityId.Value), ct);
    if (activity == null) return;

    ActivityExecutionProjection.Apply(activity, execution);
    await _activities.UpdateAsync(activity, ct);
  }
}
