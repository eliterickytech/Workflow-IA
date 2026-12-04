using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Activity;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Activities;

public record ListActivitiesQuery(
  string? Status = null,
  string? Search = null,
  string? CreatedBy = null,
  string? ProjectId = null,
  string? SubProjectId = null,
  int Page = 1,
  int PageSize = 20) : IRequest<PagedResult<ActivityDto>>;

public class ListActivitiesQueryHandler
  : IRequestHandler<ListActivitiesQuery, PagedResult<ActivityDto>>
{
  private readonly IActivityRepository _repository;
  private readonly IProjectRepository _projects;
  private readonly ISubProjectRepository _subProjects;
  private readonly IWorkflowRepository _workflows;
  private readonly IWorkflowExecutionRepository _executions;
  private readonly ICurrentUserService _currentUser;
  private readonly IUserRepository _users;

  public ListActivitiesQueryHandler(
    IActivityRepository repository,
    IProjectRepository projects,
    ISubProjectRepository subProjects,
    IWorkflowRepository workflows,
    IWorkflowExecutionRepository executions,
    ICurrentUserService currentUser,
    IUserRepository users)
  {
    _users = users;
    _repository = repository;
    _projects = projects;
    _subProjects = subProjects;
    _workflows = workflows;
    _executions = executions;
    _currentUser = currentUser;
  }

  /// <summary>Escopos aplicados em camadas: projeto (RIC-87) sempre; equipe (RIC-235)
  /// sempre que o usuario tiver squad — e nesse caso o corte por <c>CreatedBy</c> (visao
  /// "apenas as proprias") e substituido pelo da squad, que e mais amplo que as
  /// proprias e mais estreito que o projeto.
  ///
  /// <para>Ate a RIC-181 o corte de squad so valia para perfil restrito, e era controle de
  /// acesso. Aqui ele passa a ser o recorte PADRAO da tela — o de seguranca continua
  /// intacto e segue sendo o teto do que este metodo pode devolver.</para></summary>
  public async Task<PagedResult<ActivityDto>> Handle(ListActivitiesQuery query, CancellationToken ct)
  {
    var requested = Guid.TryParse(query.ProjectId, out var rp) ? rp : (Guid?)null;
    var scope = await _currentUser.GetProjectScopeAsync(requested, ct);
    var allowed = scope.AllProjects ? null : (IReadOnlyCollection<Guid>)scope.ProjectIds;
    var squadScope = await _currentUser.GetSquadViewScopeAsync(ct);
    var createdBy = squadScope is null ? query.CreatedBy : null;

    var (items, total) = await _repository.ListAsync(
      query.Status,
      query.Search,
      createdBy,
      null,
      query.SubProjectId,
      query.Page,
      query.PageSize,
      allowed,
      squadScope,
      ct);

    var allProjects = await _projects.GetAllAsync(ct);
    var projectsById = allProjects.ToDictionary(p => p.Id.Value, p => p.Name);

    var allSubProjects = await _subProjects.GetAllAsync(ct);
    var subProjectsById = allSubProjects.ToDictionary(sp => sp.Id.Value, sp => sp.Name);

    var allWorkflows = await _workflows.FindAsync(
      new PeopleBudget.Orchestrator.Domain.Specifications.AllWorkflowsSpecification(), ct);
    var workflowsById = allWorkflows.ToDictionary(w => w.Id.Value, w => w.Name);

    var execIds = items
      .Where(a => a.LastExecutionId.HasValue)
      .Select(a => a.LastExecutionId!.Value)
      .Distinct()
      .ToList();
    var progressByExec = new Dictionary<Guid, (int Done, int Total)>();
    foreach (var execId in execIds)
    {
      var exec = await _executions.GetByIdAsync(execId, ct);
      if (exec is not null)
        progressByExec[execId] = (exec.StepRuns.Count(r => r.EndedAt != null), exec.StepRuns.Count);
    }

    var executorNames = new Dictionary<Guid, string>();
    foreach (var userId in items.Select(ExecutorOf).Distinct())
    {
      var user = await _users.GetByIdAsync(new UserId(userId), ct);
      var name = user is null ? null : (string.IsNullOrWhiteSpace(user.PrimaryDisplayName) ? user.PrimaryEmail : user.PrimaryDisplayName);
      if (!string.IsNullOrWhiteSpace(name)) executorNames[userId] = name;
    }

    var usageByActivity = await _executions.GetUsageByActivitiesAsync(
      items.Select(a => a.Id.Value).ToList(), ct);

    var dtos = items
      .Select(a => (ToDto(a, projectsById, subProjectsById, workflowsById, progressByExec)
        with { ExecutorName = executorNames.GetValueOrDefault(ExecutorOf(a)) })
        .WithUsage(usageByActivity.GetValueOrDefault(a.Id.Value)))
      .ToList();
    return new PagedResult<ActivityDto>(dtos, total, query.Page, query.PageSize);
  }

  /// <summary>Quem executa a atividade: quem rodou a ultima execucao; sem execucao, o
  /// responsavel; sem responsavel, quem cadastrou.</summary>
  private static Guid ExecutorOf(Activity a) => a.LastExecutedBy ?? a.UserId ?? a.CreatedBy;

  private static ActivityDto ToDto(
    Activity a,
    IReadOnlyDictionary<Guid, string> projectsById,
    IReadOnlyDictionary<Guid, string> subProjectsById,
    IReadOnlyDictionary<Guid, string> workflowsById,
    IReadOnlyDictionary<Guid, (int Done, int Total)> progressByExec)
  {
    projectsById.TryGetValue(a.ProjectId, out var projectName);
    workflowsById.TryGetValue(a.WorkflowId.Value, out var workflowName);
    var subNames = a.SubProjectIds
      .Select(g => subProjectsById.TryGetValue(g, out var n) ? n : null)
      .Where(n => !string.IsNullOrEmpty(n))
      .Select(n => n!)
      .ToList();

    int? stepsDone = null, stepsTotal = null;
    if (a.LastExecutionId is Guid execId
        && progressByExec.TryGetValue(execId, out var prog)
        && prog.Total > 0)
    {
      stepsDone = prog.Done;
      stepsTotal = prog.Total;
    }
    else if (ExecutionStatusCatalog.GetEnumNameOrNull(a.LastExecutionStatusId)
             == nameof(EExecutionStatus.Completed))
    {
      stepsDone = 1;
      stepsTotal = 1;
    }

    return new ActivityDto(
      a.Id.Value.ToString(),
      a.Code,
      a.Title,
      a.Description,
      a.Sprint,
      a.WorkflowId.Value.ToString(),
      workflowName,
      a.ProjectId.ToString(),
      projectName,
      a.SubProjectIds.Select(g => g.ToString()).ToList(),
      subNames.Count > 0 ? subNames : null,
      a.IsActive,
      a.CreatedAt,
      a.CreatedBy.ToString(),
      a.UpdatedAt,
      a.UpdatedBy?.ToString(),
      a.LastExecutionId?.ToString(),
      ExecutionStatusCatalog.GetEnumNameOrNull(a.LastExecutionStatusId),
      a.LastExecutionStatusId?.ToString(),
      a.LastExecutionStartedAt,
      a.LastExecutionCompletedAt,
      a.LastExecutedBy?.ToString(),
      stepsDone,
      stepsTotal,
      a.Estimate,
      a.UserId?.ToString(),
      a.SquadId?.ToString());
  }
}
