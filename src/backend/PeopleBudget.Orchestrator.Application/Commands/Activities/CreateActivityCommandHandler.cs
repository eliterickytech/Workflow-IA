using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Activity;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Activities;

public class CreateActivityCommandHandler : IRequestHandler<CreateActivityCommand, ActivityDto>
{
  private readonly IActivityRepository _activities;
  private readonly IWorkflowRepository _workflows;
  private readonly IProjectRepository _projects;
  private readonly ISubProjectRepository _subProjects;
  private readonly ICatalogSyncService _catalogSync;
  private readonly IUserRepository _users;
  private readonly ICurrentUserService _currentUser;

  public CreateActivityCommandHandler(
    IActivityRepository activities,
    IWorkflowRepository workflows,
    IProjectRepository projects,
    ISubProjectRepository subProjects,
    ICatalogSyncService catalogSync,
    IUserRepository users,
    ICurrentUserService currentUser)
  {
    _activities = activities;
    _workflows = workflows;
    _projects = projects;
    _subProjects = subProjects;
    _catalogSync = catalogSync;
    _users = users;
    _currentUser = currentUser;
  }

  public async Task<ActivityDto> Handle(CreateActivityCommand command, CancellationToken ct)
  {
    var req = command.Request;

    if (string.IsNullOrWhiteSpace(req.Code))
      throw new DomainException("Code e obrigatorio.");
    if (string.IsNullOrWhiteSpace(req.Title))
      throw new DomainException("Title e obrigatorio.");
    if (string.IsNullOrWhiteSpace(req.WorkflowId))
      throw new DomainException("WorkflowId e obrigatorio.");
    if (string.IsNullOrWhiteSpace(req.ProjectId) || !Guid.TryParse(req.ProjectId, out var projectGuid))
      throw new DomainException("ProjectId e obrigatorio (Guid valido).");
    if (req.Estimate <= 0)
      throw new DomainException("Estimate e obrigatorio e deve ser maior que zero.");

    var workflowId = WorkflowId.FromString(req.WorkflowId);
    var workflow = await _workflows.GetByIdAsync(workflowId, ct);
    if (workflow == null)
    {
      var all = await _workflows.FindAsync(
        new PeopleBudget.Orchestrator.Domain.Specifications.ActiveWorkflowSpecification(), ct);
      workflow = all.FirstOrDefault(w => w.Id.Value == workflowId.Value);
    }
    if (workflow == null)
      throw new DomainException($"Workflow '{req.WorkflowId}' nao encontrado.");

    var project = await _projects.GetByIdAsync(new ProjectId(projectGuid), ct);
    if (project == null)
    {
      var allProjects = await _projects.GetAllAsync(ct);
      project = allProjects.FirstOrDefault(p => p.Id.Value == projectGuid);
    }
    if (project == null)
      throw new DomainException($"Project '{req.ProjectId}' nao encontrado.");

    var subProjectGuids = new List<Guid>();
    if (req.SubProjectIds != null)
    {
      foreach (var s in req.SubProjectIds)
      {
        if (!Guid.TryParse(s, out var g))
          throw new DomainException($"SubProjectId invalido: '{s}'.");
        var sp = await _subProjects.GetByIdAsync(new SubProjectId(g), ct);
        if (sp == null)
        {
          var allSp = await _subProjects.GetAllAsync(ct);
          sp = allSp.FirstOrDefault(x => x.Id.Value == g);
        }
        if (sp == null)
          throw new DomainException($"SubProject '{s}' nao encontrado.");
        subProjectGuids.Add(sp.Id.Value);
      }
    }

    var projectSubProjectIds = project.SubProjects.Select(sp => sp.Id.Value).ToHashSet();
    var foreignSubProjects = subProjectGuids.Where(g => !projectSubProjectIds.Contains(g)).ToList();
    if (foreignSubProjects.Count > 0)
      throw new DomainException(
        $"SubProjects nao pertencem ao projeto '{project.Name}': {string.Join(", ", foreignSubProjects)}.");

    var squadId = await ResolveCreatorSquadIdAsync(command.CreatedBy, project.Id.Value, ct);
    var squadScope = await _currentUser.GetSquadScopeAsync(ct);
    if (squadScope is not null && squadId is null)
      throw new DomainException(
        "Usuario sem squad no projeto nao pode criar atividades (RIC-181: squad obrigatoria).");

    var activity = Activity.Create(
      req.Code.Trim(),
      req.Title.Trim(),
      req.Description ?? string.Empty,
      req.Sprint ?? string.Empty,
      workflowId,
      project.Id.Value,
      subProjectGuids,
      command.CreatedBy,
      req.Estimate);

    activity.AssignOwnership(command.CreatedBy, squadId, command.CreatedBy);

    await _activities.AddAsync(activity, ct);

    string? catalogSyncWarning = null;
    try
    {
      var syncScope = new CatalogSyncScope(command.CreatedBy, project.Id.Value)
      {
        AccessibleProjectIds = new[] { project.Id.Value }
      };
      var syncStatus = await _catalogSync.GetStatusAsync(syncScope, ct);
      var drift = syncStatus.Families.Sum(f => f.DriftCount);
      if (drift > 0)
        catalogSyncWarning =
          $"{drift} arquivo(s) dessincronizado(s) entre o seu disco e o banco. Rode a Sincronizacao do ambiente.";
    }
    catch
    {
    }

    return new ActivityDto(
      activity.Id.Value.ToString(),
      activity.Code,
      activity.Title,
      activity.Description,
      activity.Sprint,
      activity.WorkflowId.Value.ToString(),
      workflow.Name,
      activity.ProjectId.ToString(),
      project.Name,
      activity.SubProjectIds.Select(g => g.ToString()).ToList(),
      null,
      activity.IsActive,
      activity.CreatedAt,
      activity.CreatedBy.ToString(),
      activity.UpdatedAt,
      activity.UpdatedBy?.ToString(),
      null, null, null, null, null, null,
      null, null,
      activity.Estimate,
      activity.UserId?.ToString(),
      activity.SquadId?.ToString(),
      catalogSyncWarning);
  }

  /// <summary>Primeira squad do membership do criador no projeto da atividade
  /// (RIC-181: toda atividade nasce com a squad do criador). <c>null</c> quando o
  /// criador nao tem membership ou squad no projeto — permitido apenas para perfis
  /// nao restritos (a atividade fica visivel so a eles ate ganhar squad).</summary>
  private async Task<Guid?> ResolveCreatorSquadIdAsync(Guid createdBy, Guid projectId, CancellationToken ct)
  {
    var creator = await _users.GetByIdAsync(new UserId(createdBy), ct);
    var membership = creator?.Projects.FirstOrDefault(m => m.ProjectId.Value == projectId);
    return membership?.SquadIds.Select(s => (Guid?)s.Value).FirstOrDefault();
  }
}
