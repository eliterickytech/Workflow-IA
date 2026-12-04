using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Activities;

public class DeleteActivityCommandHandler : IRequestHandler<DeleteActivityCommand, bool>
{
  private readonly IActivityRepository _activities;
  private readonly ICurrentUserService _currentUser;

  public DeleteActivityCommandHandler(IActivityRepository activities, ICurrentUserService currentUser)
  {
    _activities = activities;
    _currentUser = currentUser;
  }

  public async Task<bool> Handle(DeleteActivityCommand cmd, CancellationToken ct)
  {
    if (!Guid.TryParse(cmd.ActivityId, out var g))
      throw new DomainException($"ActivityId invalido: '{cmd.ActivityId}'.");

    var activity = await _activities.GetByIdAsync(new ActivityId(g), ct);
    if (activity is null) return false;

    ActivitySquadAccessPolicy.EnsureCanAccess(activity, await _currentUser.GetSquadScopeAsync(ct));
    return await _activities.DeleteAsync(new ActivityId(g), ct);
  }
}
