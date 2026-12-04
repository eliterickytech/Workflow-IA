using MediatR;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Cli;

/// <summary>Contexto minimo para montar o prompt de inicio de uma sessao CLI a
/// partir de uma atividade.</summary>
public sealed record CliStartContext(
  Guid ActivityId, string Code, string Title, Guid WorkflowId, string? ProjectName);

/// <summary>Resolve a atividade e o projeto associado (com fallback por varredura
/// quando o id direto nao casa). Retorna null quando a atividade nao existe.</summary>
public record GetCliStartContextQuery(Guid ActivityId) : IRequest<CliStartContext?>;

public sealed class GetCliStartContextQueryHandler : IRequestHandler<GetCliStartContextQuery, CliStartContext?>
{
  private readonly IActivityRepository _activities;
  private readonly IProjectRepository _projects;

  public GetCliStartContextQueryHandler(IActivityRepository activities, IProjectRepository projects)
  {
    _activities = activities;
    _projects = projects;
  }

  public async Task<CliStartContext?> Handle(GetCliStartContextQuery request, CancellationToken cancellationToken)
  {
    var activity = await _activities.GetByIdAsync(new ActivityId(request.ActivityId), cancellationToken);
    if (activity is null)
      return null;

    var project = await _projects.GetByIdAsync(new ProjectId(activity.ProjectId), cancellationToken);
    if (project is null)
    {
      var all = await _projects.GetAllAsync(cancellationToken);
      project = all.FirstOrDefault(p => p.Id.Value == activity.ProjectId);
    }

    return new CliStartContext(
      activity.Id.Value, activity.Code, activity.Title, activity.WorkflowId.Value, project?.Name);
  }
}
