using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Workflow;
using PeopleBudget.Orchestrator.Application.Commands.Activities;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Activities;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
// Aliases de tipo pros aggregates: os segmentos de namespace "Activity",
// "Project" e "Workflow" colidem com os TIPOS homonimos (CS0118/CS0234).
// Referenciamos os tipos sempre via alias; nao importamos esses namespaces.
using ActivityAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Activity.Activity;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;
using SubProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.SubProject;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using UserMembership = PeopleBudget.Orchestrator.Domain.Aggregates.User.UserProjectMembership;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;
using WorkflowExecutionAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowExecution;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Activities;

// Cobre Commands/Activities e Queries/Activities. Foco: validacoes de entrada,
// resolucao de FKs (workflow/project/subproject) com fallback in-memory,
// invariante de integridade dos subprojetos e mapeamento para DTO.
public class ActivityHandlersTests
{
  private readonly IActivityRepository _activities = Substitute.For<IActivityRepository>();
  private readonly IWorkflowRepository _workflows = Substitute.For<IWorkflowRepository>();
  private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
  private readonly ISubProjectRepository _subProjects = Substitute.For<ISubProjectRepository>();
  private readonly IWorkflowExecutionRepository _executions = Substitute.For<IWorkflowExecutionRepository>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly ILlmProviderReadinessService _readiness = Substitute.For<ILlmProviderReadinessService>();
  private readonly IWorkflowExecutor _executor = Substitute.For<IWorkflowExecutor>();
  private readonly ICatalogSyncService _catalogSync = Substitute.For<ICatalogSyncService>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  /// <summary>Default: usuario NAO restrito e sem equipe (escopo de squad null nos DOIS
  /// metodos). O NSubstitute auto-mockaria a colecao (vazia = "restrito sem squad"),
  /// virando o default da classe de cabeca para baixo — por isso o stub explicito.
  ///
  /// <para>O escopo de VISAO (RIC-235) entra aqui pelo mesmo motivo: a listagem passou a
  /// le-lo no lugar do de seguranca, e sem stub o default da classe deixaria de existir.</para></summary>
  public ActivityHandlersTests()
  {
    _currentUser.GetSquadScopeAsync(Arg.Any<CancellationToken>())
      .Returns(Task.FromResult<IReadOnlyCollection<Guid>?>(null));
    _currentUser.GetSquadViewScopeAsync(Arg.Any<CancellationToken>())
      .Returns(Task.FromResult<IReadOnlyCollection<Guid>?>(null));
  }

  private static WorkflowAggregate NewWorkflow()
    => WorkflowAggregate.Create("SDD Simple", "fluxo sdd", EWorkflowType.Simple, EWorkflowContext.General, Guid.NewGuid());

  private static ProjectAggregate NewProject()
    => ProjectAggregate.Create("HR-PEOPLEBUDGET", "hr-peoplebudget", "Produto", Guid.NewGuid());

  private static ActivityAggregate NewActivity(
    WorkflowAggregate workflow, Guid projectId, IEnumerable<Guid>? subs = null)
    => ActivityAggregate.Create(
      "DRH-1", "Titulo", "Descricao", "S1", workflow.Id, projectId, subs, Guid.NewGuid(), 5m);

  // ---------- CreateActivityCommandHandler ----------

  private CreateActivityCommandHandler NewCreateHandler()
  {
    _catalogSync.GetStatusAsync(Arg.Any<CatalogSyncScope>(), Arg.Any<CancellationToken>())
      .Returns(new CatalogSyncStatus(true, null, new List<CatalogFamilyStatus>()));
    return new(_activities, _workflows, _projects, _subProjects, _catalogSync, _users, _currentUser);
  }

  private static CreateActivityRequest CreateReq(
    WorkflowAggregate workflow, ProjectAggregate project, List<string>? subs = null, decimal estimate = 5m)
    => new("drh-1", "Titulo", "Desc", "S1", workflow.Id.Value.ToString(), project.Id.Value.ToString(), estimate, subs);

  [Fact]
  public async Task Create_HappyPath_PersistsAndReturnsDto()
  {
    var workflow = NewWorkflow();
    var project = NewProject();
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    var actor = Guid.NewGuid();

    var dto = await NewCreateHandler().Handle(
      new CreateActivityCommand(CreateReq(workflow, project), actor), CancellationToken.None);

    await _activities.Received(1).AddAsync(Arg.Any<ActivityAggregate>(), Arg.Any<CancellationToken>());
    Assert.Equal("drh-1", dto.Code);
    Assert.Equal(workflow.Name, dto.WorkflowName);
    Assert.Equal(project.Name, dto.ProjectName);
    Assert.Equal(project.Id.Value.ToString(), dto.ProjectId);
    Assert.Empty(dto.SubProjectIds);
    Assert.True(dto.IsActive);
    Assert.Equal(actor.ToString(), dto.CreatedBy);
    Assert.Equal(5m, dto.Estimate);
    Assert.Null(dto.CatalogSyncWarning); // sem drift -> sem aviso
  }

  // RIC-63 T14: gate por sincronia. Com drift, a atividade e criada (nao bloqueia
  // por default) mas o DTO carrega o aviso.
  [Fact]
  public async Task Create_WhenCatalogsDrift_AttachesWarning_ButStillCreates()
  {
    var workflow = NewWorkflow();
    var project = NewProject();
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    _catalogSync.GetStatusAsync(Arg.Any<CatalogSyncScope>(), Arg.Any<CancellationToken>())
      .Returns(new CatalogSyncStatus(true, null, new List<CatalogFamilyStatus> { new("skills", "h", 10, 3) }));

    var handler = new CreateActivityCommandHandler(
      _activities, _workflows, _projects, _subProjects, _catalogSync, _users, _currentUser);
    var dto = await handler.Handle(
      new CreateActivityCommand(CreateReq(workflow, project), Guid.NewGuid()), CancellationToken.None);

    Assert.NotNull(dto.CatalogSyncWarning);
    await _activities.Received(1).AddAsync(Arg.Any<ActivityAggregate>(), Arg.Any<CancellationToken>());
  }

  /// <summary>O aviso tem que ler o escopo (usuario, projeto) do criador. Lendo o escopo
  /// System — o do warm-up de boot — a tela mostrava um numero de outro escopo, que o
  /// usuario nao conseguia zerar sincronizando o proprio ambiente.</summary>
  [Fact]
  public async Task Create_ReadsCatalogStatusFromTheCreatorScope_NotSystem()
  {
    var workflow = NewWorkflow();
    var project = NewProject();
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);

    CatalogSyncScope? used = null;
    _catalogSync.GetStatusAsync(Arg.Do<CatalogSyncScope>(s => used = s), Arg.Any<CancellationToken>())
      .Returns(new CatalogSyncStatus(true, null, new List<CatalogFamilyStatus>()));

    var actor = Guid.NewGuid();
    var handler = new CreateActivityCommandHandler(
      _activities, _workflows, _projects, _subProjects, _catalogSync, _users, _currentUser);
    await handler.Handle(new CreateActivityCommand(CreateReq(workflow, project), actor), CancellationToken.None);

    Assert.NotNull(used);
    Assert.Equal(actor, used!.UserId);
    Assert.Equal(project.Id.Value, used.ProjectId);
    Assert.NotEqual(CatalogSyncScope.System, used);
  }

  [Fact]
  public async Task Create_WithSubProjectsOfProject_ResolvesAndPersists()
  {
    var workflow = NewWorkflow();
    var project = NewProject();
    var sub = project.AddSubProject("Worker", "Worker", "d", null, null, Guid.NewGuid());
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    _subProjects.GetByIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns(sub);

    var dto = await NewCreateHandler().Handle(
      new CreateActivityCommand(
        CreateReq(workflow, project, new List<string> { sub.Id.Value.ToString() }), Guid.NewGuid()),
      CancellationToken.None);

    var id = Assert.Single(dto.SubProjectIds);
    Assert.Equal(sub.Id.Value.ToString(), id);
  }

  [Fact]
  public async Task Create_WhenWorkflowMissingById_UsesFindFallback()
  {
    var workflow = NewWorkflow();
    var project = NewProject();
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns((WorkflowAggregate?)null);
    _workflows.FindAsync(Arg.Any<ISpecification<WorkflowAggregate>>(), Arg.Any<CancellationToken>())
      .Returns(new List<WorkflowAggregate> { workflow });
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);

    var dto = await NewCreateHandler().Handle(
      new CreateActivityCommand(CreateReq(workflow, project), Guid.NewGuid()), CancellationToken.None);

    Assert.Equal(workflow.Name, dto.WorkflowName);
  }

  [Fact]
  public async Task Create_WhenProjectMissingById_UsesGetAllFallback()
  {
    var workflow = NewWorkflow();
    var project = NewProject();
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns((ProjectAggregate?)null);
    _projects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate> { project });

    var dto = await NewCreateHandler().Handle(
      new CreateActivityCommand(CreateReq(workflow, project), Guid.NewGuid()), CancellationToken.None);

    Assert.Equal(project.Name, dto.ProjectName);
  }

  [Fact]
  public async Task Create_WhenSubProjectMissingById_UsesGetAllFallback()
  {
    var workflow = NewWorkflow();
    var project = NewProject();
    var sub = project.AddSubProject("Worker", "Worker", "d", null, null, Guid.NewGuid());
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    _subProjects.GetByIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>())
      .Returns((SubProjectAggregate?)null);
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SubProjectAggregate>)
        new List<SubProjectAggregate> { sub });

    var dto = await NewCreateHandler().Handle(
      new CreateActivityCommand(
        CreateReq(workflow, project, new List<string> { sub.Id.Value.ToString() }), Guid.NewGuid()),
      CancellationToken.None);

    Assert.Single(dto.SubProjectIds);
  }

  [Theory]
  [InlineData("", "T", true, 5)]     // Code em branco
  [InlineData("C", "", true, 5)]     // Title em branco
  [InlineData("C", "T", false, 5)]   // WorkflowId em branco
  [InlineData("C", "T", true, 0)]    // Estimate <= 0
  public async Task Create_WithInvalidRequiredFields_ThrowsDomainException(
    string code, string title, bool withWorkflow, int estimate)
  {
    var req = new CreateActivityRequest(
      code, title, "d", "S1",
      withWorkflow ? Guid.NewGuid().ToString() : "",
      Guid.NewGuid().ToString(), estimate);

    await Assert.ThrowsAsync<DomainException>(
      () => NewCreateHandler().Handle(new CreateActivityCommand(req, Guid.NewGuid()), CancellationToken.None));
  }

  [Fact]
  public async Task Create_WithInvalidProjectId_ThrowsDomainException()
  {
    var req = new CreateActivityRequest("C", "T", "d", "S1", Guid.NewGuid().ToString(), "nao-guid", 5m);

    await Assert.ThrowsAsync<DomainException>(
      () => NewCreateHandler().Handle(new CreateActivityCommand(req, Guid.NewGuid()), CancellationToken.None));
  }

  [Fact]
  public async Task Create_WhenWorkflowNotFound_ThrowsDomainException()
  {
    var project = NewProject();
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns((WorkflowAggregate?)null);
    _workflows.FindAsync(Arg.Any<ISpecification<WorkflowAggregate>>(), Arg.Any<CancellationToken>())
      .Returns(new List<WorkflowAggregate>());
    var req = new CreateActivityRequest("C", "T", "d", "S1", Guid.NewGuid().ToString(), project.Id.Value.ToString(), 5m);

    await Assert.ThrowsAsync<DomainException>(
      () => NewCreateHandler().Handle(new CreateActivityCommand(req, Guid.NewGuid()), CancellationToken.None));
  }

  [Fact]
  public async Task Create_WhenProjectNotFound_ThrowsDomainException()
  {
    var workflow = NewWorkflow();
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns((ProjectAggregate?)null);
    _projects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate>());
    var req = new CreateActivityRequest("C", "T", "d", "S1", workflow.Id.Value.ToString(), Guid.NewGuid().ToString(), 5m);

    await Assert.ThrowsAsync<DomainException>(
      () => NewCreateHandler().Handle(new CreateActivityCommand(req, Guid.NewGuid()), CancellationToken.None));
  }

  [Fact]
  public async Task Create_WithInvalidSubProjectId_ThrowsDomainException()
  {
    var workflow = NewWorkflow();
    var project = NewProject();
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);

    await Assert.ThrowsAsync<DomainException>(
      () => NewCreateHandler().Handle(
        new CreateActivityCommand(
          CreateReq(workflow, project, new List<string> { "nao-guid" }), Guid.NewGuid()),
        CancellationToken.None));
  }

  [Fact]
  public async Task Create_WhenSubProjectNotFound_ThrowsDomainException()
  {
    var workflow = NewWorkflow();
    var project = NewProject();
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    _subProjects.GetByIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>())
      .Returns((SubProjectAggregate?)null);
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SubProjectAggregate>)
        new List<SubProjectAggregate>());

    await Assert.ThrowsAsync<DomainException>(
      () => NewCreateHandler().Handle(
        new CreateActivityCommand(
          CreateReq(workflow, project, new List<string> { Guid.NewGuid().ToString() }), Guid.NewGuid()),
        CancellationToken.None));
  }

  [Fact]
  public async Task Create_WhenSubProjectForeignToProject_ThrowsDomainException()
  {
    var workflow = NewWorkflow();
    var project = NewProject(); // sem subprojetos
    // Subprojeto que existe mas NAO pertence ao projeto -> viola a invariante.
    var foreign = SubProjectAggregate
      .Create("Outro", "Outro", "d", null, null, Guid.NewGuid());
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    _subProjects.GetByIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns(foreign);

    await Assert.ThrowsAsync<DomainException>(
      () => NewCreateHandler().Handle(
        new CreateActivityCommand(
          CreateReq(workflow, project, new List<string> { foreign.Id.Value.ToString() }), Guid.NewGuid()),
        CancellationToken.None));
  }

  // ---------- UpdateActivitySubProjectsCommandHandler ----------

  private UpdateActivitySubProjectsCommandHandler NewUpdateSubProjectsHandler()
    => new(_activities, _subProjects, _projects, _currentUser);

  [Fact]
  public async Task UpdateSubProjects_HappyPath_ReplacesAndReturnsNames()
  {
    var workflow = NewWorkflow();
    var project = NewProject();
    var sub = project.AddSubProject("Worker", "Worker", "d", null, null, Guid.NewGuid());
    var activity = NewActivity(workflow, project.Id.Value);
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _subProjects.GetByIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns(sub);
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SubProjectAggregate>)
        new List<SubProjectAggregate> { sub });
    var updatedBy = Guid.NewGuid();

    var dto = await NewUpdateSubProjectsHandler().Handle(
      new UpdateActivitySubProjectsCommand(
        activity.Id.Value.ToString(), new List<string> { sub.Id.Value.ToString() }, updatedBy),
      CancellationToken.None);

    Assert.Single(dto.SubProjectIds);
    Assert.Equal(sub.Id.Value.ToString(), dto.SubProjectIds[0]);
    Assert.NotNull(dto.SubProjectNames);
    Assert.Equal("Worker", dto.SubProjectNames![0]);
    Assert.Equal(project.Name, dto.ProjectName);
    Assert.Equal(updatedBy.ToString(), dto.UpdatedBy);
    await _activities.Received(1).UpdateAsync(activity, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task UpdateSubProjects_WhenProjectNull_SkipsInvariantAndReturnsNoNames()
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns((ProjectAggregate?)null);
    _projects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate>());
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SubProjectAggregate>)
        new List<SubProjectAggregate>());

    // SubProjectIds null -> ramo "?? new List<string>()"; nenhum subprojeto resolvido.
    var dto = await NewUpdateSubProjectsHandler().Handle(
      new UpdateActivitySubProjectsCommand(activity.Id.Value.ToString(), null!, Guid.NewGuid()),
      CancellationToken.None);

    Assert.Empty(dto.SubProjectIds);
    Assert.Null(dto.SubProjectNames);
    Assert.Null(dto.ProjectName);
    await _activities.Received(1).UpdateAsync(activity, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task UpdateSubProjects_WithInvalidActivityId_ThrowsDomainException()
  {
    await Assert.ThrowsAsync<DomainException>(
      () => NewUpdateSubProjectsHandler().Handle(
        new UpdateActivitySubProjectsCommand("nao-guid", new List<string>(), Guid.NewGuid()),
        CancellationToken.None));
  }

  [Fact]
  public async Task UpdateSubProjects_WhenActivityNotFound_ThrowsDomainException()
  {
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns((ActivityAggregate?)null);

    await Assert.ThrowsAsync<DomainException>(
      () => NewUpdateSubProjectsHandler().Handle(
        new UpdateActivitySubProjectsCommand(Guid.NewGuid().ToString(), new List<string>(), Guid.NewGuid()),
        CancellationToken.None));
  }

  [Fact]
  public async Task UpdateSubProjects_WithInvalidSubProjectId_ThrowsDomainException()
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);

    await Assert.ThrowsAsync<DomainException>(
      () => NewUpdateSubProjectsHandler().Handle(
        new UpdateActivitySubProjectsCommand(
          activity.Id.Value.ToString(), new List<string> { "nao-guid" }, Guid.NewGuid()),
        CancellationToken.None));
  }

  [Fact]
  public async Task UpdateSubProjects_WhenSubProjectNotFound_ThrowsDomainException()
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _subProjects.GetByIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>())
      .Returns((SubProjectAggregate?)null);
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SubProjectAggregate>)
        new List<SubProjectAggregate>());

    await Assert.ThrowsAsync<DomainException>(
      () => NewUpdateSubProjectsHandler().Handle(
        new UpdateActivitySubProjectsCommand(
          activity.Id.Value.ToString(), new List<string> { Guid.NewGuid().ToString() }, Guid.NewGuid()),
        CancellationToken.None));
  }

  [Fact]
  public async Task UpdateSubProjects_WhenSubProjectForeign_ThrowsDomainException()
  {
    var workflow = NewWorkflow();
    var project = NewProject(); // sem subprojetos
    var activity = NewActivity(workflow, project.Id.Value);
    var foreign = SubProjectAggregate
      .Create("Outro", "Outro", "d", null, null, Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _subProjects.GetByIdAsync(Arg.Any<SubProjectId>(), Arg.Any<CancellationToken>()).Returns(foreign);
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);

    await Assert.ThrowsAsync<DomainException>(
      () => NewUpdateSubProjectsHandler().Handle(
        new UpdateActivitySubProjectsCommand(
          activity.Id.Value.ToString(), new List<string> { foreign.Id.Value.ToString() }, Guid.NewGuid()),
        CancellationToken.None));
  }

  // ---------- DeleteActivityCommandHandler ----------

  private DeleteActivityCommandHandler NewDeleteHandler()
    => new(_activities, _currentUser);

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public async Task Delete_WithValidId_ReturnsRepositoryResult(bool deleted)
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _activities.DeleteAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(deleted);

    var result = await NewDeleteHandler().Handle(
      new DeleteActivityCommand(activity.Id.Value.ToString()), CancellationToken.None);

    Assert.Equal(deleted, result);
    await _activities.Received(1).DeleteAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>());
  }

  /// <summary>RIC-181: o delete agora carrega a atividade antes (gate de squad);
  /// inexistente devolve false sem tentar apagar.</summary>
  [Fact]
  public async Task Delete_WhenActivityNotFound_ReturnsFalseWithoutDeleting()
  {
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns((ActivityAggregate?)null);

    var result = await NewDeleteHandler().Handle(
      new DeleteActivityCommand(Guid.NewGuid().ToString()), CancellationToken.None);

    Assert.False(result);
    await _activities.DidNotReceive().DeleteAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Delete_WithInvalidId_ThrowsDomainException()
  {
    await Assert.ThrowsAsync<DomainException>(
      () => NewDeleteHandler().Handle(new DeleteActivityCommand("nao-guid"), CancellationToken.None));
  }

  // ---------- ExecuteActivityCommandHandler ----------

  private ExecuteActivityCommandHandler NewExecuteHandler()
    => new(_activities, _workflows, _executions, _users, _subProjects, _readiness, _currentUser);

  [Theory]
  [InlineData("api")]
  [InlineData("cli")]
  public async Task Execute_PreservesChosenMethodInPreflightAndQueuedExecution(string route)
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    var provider = AiProviderId.CreateNew();
    _activities.GetByIdAsync(activity.Id, Arg.Any<CancellationToken>()).Returns(activity);
    _workflows.GetByIdAsync(workflow.Id, Arg.Any<CancellationToken>()).Returns(workflow);
    await NewExecuteHandler().Handle(new(activity.Id.Value.ToString(),
      new(LlmProviderId: provider.Value.ToString(), ExecutionRouteMode: route)), default);
    await _readiness.Received(1).EnsureUsableAsync(provider, Arg.Any<CancellationToken>(), route);
    await _executions.Received(1).AddAsync(Arg.Is<WorkflowExecutionAggregate>(execution =>
      execution.IsQueued && execution.ExecutionRouteMode == route && execution.LlmProviderOverrideId == provider.Value), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Execute_RequestIdReconcilesTheSameExecutionAfterLostResponse()
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    _activities.GetByIdAsync(activity.Id, Arg.Any<CancellationToken>()).Returns(activity);
    _workflows.GetByIdAsync(workflow.Id, Arg.Any<CancellationToken>()).Returns(workflow);
    WorkflowExecutionAggregate? stored = null;
    _executions.AddAsync(Arg.Any<WorkflowExecutionAggregate>(), Arg.Any<CancellationToken>())
      .Returns(call => { stored = call.Arg<WorkflowExecutionAggregate>(); return Task.CompletedTask; });
    var requestId = Guid.NewGuid();
    var command = new ExecuteActivityCommand(activity.Id.Value.ToString(), new(RequestId: requestId));
    var first = await NewExecuteHandler().Handle(command, default);
    _executions.GetByIdAsync(requestId, Arg.Any<CancellationToken>()).Returns(_ => stored);
    var retry = await NewExecuteHandler().Handle(command, default);
    Assert.Equal(requestId.ToString(), first.Id);
    Assert.Equal(first.Id, retry.Id);
    await _executions.Received(1).AddAsync(Arg.Any<WorkflowExecutionAggregate>(), Arg.Any<CancellationToken>());
    await Assert.ThrowsAsync<DomainException>(() => NewExecuteHandler().Handle(command with { Request = new(Context: "different", RequestId: requestId) }, default));
  }

  [Fact]
  public async Task Execute_RemoteSelectionDoesNotFallBackToLocal()
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    _activities.GetByIdAsync(activity.Id, Arg.Any<CancellationToken>()).Returns(activity);
    _workflows.GetByIdAsync(workflow.Id, Arg.Any<CancellationToken>()).Returns(workflow);
    await Assert.ThrowsAsync<DomainException>(() => NewExecuteHandler().Handle(
      new(activity.Id.Value.ToString(), new(ExecutionChannel: "Remote")), default));
    await _executions.DidNotReceive().AddAsync(Arg.Any<WorkflowExecutionAggregate>(), Arg.Any<CancellationToken>());
  }

  private static WorkflowExecutionAggregate NewExecution()
    => WorkflowExecutionAggregate.Start(
      new WorkflowId(Guid.NewGuid()), "S1", "atividade", "ctx", new List<string>());

  [Theory]
  [InlineData("ExpertDeveloper")]
  [InlineData("FrontendSpecialist")]
  [InlineData("CodeReviewer")]
  public async Task Execute_CodeFirstWorkflowRequiresTheHumanToSelectTheRepository(string agent)
  {
    var workflow = NewWorkflow();
    workflow.AddStep(AgentId.CreateNew(), agent, 4);
    var activity = NewActivity(workflow, Guid.NewGuid());
    _activities.GetByIdAsync(activity.Id, Arg.Any<CancellationToken>()).Returns(activity);
    _workflows.GetByIdAsync(workflow.Id, Arg.Any<CancellationToken>()).Returns(workflow);
    var error = await Assert.ThrowsAsync<DomainException>(() => NewExecuteHandler().Handle(
      new ExecuteActivityCommand(activity.Id.Value.ToString()), default));
    Assert.Contains("Selecione o subprojeto", error.Message);
    await _executions.DidNotReceive().AddAsync(Arg.Any<WorkflowExecutionAggregate>(), Arg.Any<CancellationToken>());
  }

  /// <summary>
  /// RIC-119: o disparo apenas ENFILEIRA. Antes ele aguardava o workflow inteiro dentro do
  /// request HTTP — sair da tela ou reiniciar a API deixava a execucao orfa.
  /// </summary>
  [Fact]
  public async Task Execute_HappyPath_EnfileiraSemConduzirOWorkflow()
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);

    var dto = await NewExecuteHandler().Handle(
      new ExecuteActivityCommand(activity.Id.Value.ToString()), CancellationToken.None);

    Assert.Equal("Pending", dto.Status);
    await _executions.Received(1).AddAsync(
      Arg.Is<WorkflowExecutionAggregate>(e => e.IsQueued), Arg.Any<CancellationToken>());
    await _activities.Received(1).UpdateAsync(activity, Arg.Any<CancellationToken>());
  }

  /// <summary>
  /// RIC-227 (Frente 6): atividade com execucao em aberto NAO aceita novo disparo.
  ///
  /// Em 03/08 a mesma atividade aceitou tres disparos, com duas CLIs trabalhando nela em
  /// paralelo: gastam token em dobro, escrevem no mesmo repositorio e a tela segue apenas a
  /// mais recente — a anterior continua rodando, invisivel para quem acompanha.
  /// </summary>
  [Theory]
  [InlineData(EExecutionStatus.Running)]
  [InlineData(EExecutionStatus.Pending)]
  [InlineData(EExecutionStatus.AwaitingApproval)]
  public async Task Execute_WithOpenExecution_RecusaOSegundoDisparo(EExecutionStatus status)
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);

    var open = NewExecution();
    _executions.FindOpenByActivityAsync(activity.Id.Value, Arg.Any<CancellationToken>()).Returns(open);

    var exception = await Assert.ThrowsAsync<DomainException>(() =>
      NewExecuteHandler().Handle(
        new ExecuteActivityCommand(activity.Id.Value.ToString()), CancellationToken.None));

    Assert.Contains("ja tem uma execucao", exception.Message);
    await _executions.DidNotReceive().AddAsync(
      Arg.Any<WorkflowExecutionAggregate>(), Arg.Any<CancellationToken>());
  }

  /// <summary>A recusa diz COMO sair da situacao: so bloquear deixaria o operador sem
  /// saida.</summary>
  [Fact]
  public async Task Execute_WithOpenExecution_MensagemDizOQueFazer()
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _executions.FindOpenByActivityAsync(activity.Id.Value, Arg.Any<CancellationToken>())
      .Returns(NewExecution());

    var exception = await Assert.ThrowsAsync<DomainException>(() =>
      NewExecuteHandler().Handle(
        new ExecuteActivityCommand(activity.Id.Value.ToString()), CancellationToken.None));

    Assert.Contains("cancele", exception.Message, StringComparison.OrdinalIgnoreCase);
  }

  /// <summary>Sem execucao em aberto, o disparo segue normalmente.</summary>
  [Fact]
  public async Task Execute_WithoutOpenExecution_Enfileira()
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _executions.FindOpenByActivityAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
      .Returns((WorkflowExecutionAggregate?)null);

    var dto = await NewExecuteHandler().Handle(
      new ExecuteActivityCommand(activity.Id.Value.ToString()), CancellationToken.None);

    Assert.Equal("Pending", dto.Status);
  }

  /// <summary>RIC-227 (Frente 1): o disparo pelo Portal nao manda projetos, entao a
  /// execucao os deriva dos SUBPROJETOS DA ATIVIDADE. Sem isso os agentes rodavam sem
  /// saber em qual repositorio estavam trabalhando.</summary>
  [Fact]
  public async Task Execute_WithoutProjectsInRequest_DerivesThemFromActivitySubProjects()
  {
    var workflow = NewWorkflow();
    var subProject = SubProjectAggregate.Create(
      "hr-peoplebudget-ui", "UI", "front", null, "repo/ui", Guid.NewGuid());
    var activity = NewActivity(workflow, Guid.NewGuid(), new[] { subProject.Id.Value });
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns(new List<SubProjectAggregate> { subProject });

    await NewExecuteHandler().Handle(
      new ExecuteActivityCommand(
        activity.Id.Value.ToString(),
        new ExecuteActivityRequest(UserId: Guid.NewGuid().ToString())),
      CancellationToken.None);

    await _executions.Received(1).AddAsync(
      Arg.Is<WorkflowExecutionAggregate>(e => e.Projects.Contains("hr-peoplebudget-ui")),
      Arg.Any<CancellationToken>());
  }

  /// <summary>Lista explicita no request continua vencendo o cadastro: quem chama por
  /// API sabendo o alvo nao pode ser sobrescrito pelos subprojetos da atividade.</summary>
  [Fact]
  public async Task Execute_WithExplicitProjects_KeepsRequestListOverActivitySubProjects()
  {
    var workflow = NewWorkflow();
    var subProject = SubProjectAggregate.Create(
      "hr-peoplebudget-ui", "UI", "front", null, "repo/ui", Guid.NewGuid());
    var activity = NewActivity(workflow, Guid.NewGuid(), new[] { subProject.Id.Value });
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns(new List<SubProjectAggregate> { subProject });

    await NewExecuteHandler().Handle(
      new ExecuteActivityCommand(
        activity.Id.Value.ToString(),
        new ExecuteActivityRequest(Projects: new List<string> { "escolhido-a-mao" }, UserId: Guid.NewGuid().ToString())),
      CancellationToken.None);

    await _executions.Received(1).AddAsync(
      Arg.Is<WorkflowExecutionAggregate>(e =>
        e.Projects.Contains("escolhido-a-mao") && !e.Projects.Contains("hr-peoplebudget-ui")),
      Arg.Any<CancellationToken>());
  }

  /// <summary>Criterio de aceite do T03: nenhuma etapa roda no request.</summary>
  [Fact]
  public async Task Execute_NaoChamaOExecutor()
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);

    await NewExecuteHandler().Handle(
      new ExecuteActivityCommand(activity.Id.Value.ToString()), CancellationToken.None);

    await _executor.DidNotReceiveWithAnyArgs().ExecuteAsync(
      default!, default!, default!, default!, default!);
    await _executor.DidNotReceiveWithAnyArgs().RunClaimedAsync(default!, default!);
  }

  [Fact]
  public async Task Execute_WithProjectsAndUser_PassesTrimmedContextAndProjects()
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    var request = new ExecuteActivityRequest(
      Context: "  meu contexto  ",
      Projects: new List<string> { "Alpha", "Alpha", "  " },
      UserId: Guid.NewGuid().ToString());

    await NewExecuteHandler().Handle(
      new ExecuteActivityCommand(activity.Id.Value.ToString(), request), CancellationToken.None);

    await _executions.Received(1).AddAsync(
      Arg.Is<WorkflowExecutionAggregate>(e =>
        e.Context == "meu contexto"
        && e.Projects.Count == 1 && e.Projects.Contains("Alpha")
        && e.OwnerUserId != null),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Execute_WhenActivityNotFound_ThrowsDomainException()
  {
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns((ActivityAggregate?)null);

    await Assert.ThrowsAsync<DomainException>(
      () => NewExecuteHandler().Handle(
        new ExecuteActivityCommand(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  [Fact]
  public async Task Execute_WhenActivityInactive_ThrowsDomainException()
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    activity.Deactivate(Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);

    await Assert.ThrowsAsync<DomainException>(
      () => NewExecuteHandler().Handle(
        new ExecuteActivityCommand(activity.Id.Value.ToString()), CancellationToken.None));
  }

  [Fact]
  public async Task Execute_WhenWorkflowNotFound_ThrowsDomainException()
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns((WorkflowAggregate?)null);

    await Assert.ThrowsAsync<DomainException>(
      () => NewExecuteHandler().Handle(
        new ExecuteActivityCommand(activity.Id.Value.ToString()), CancellationToken.None));
  }

  [Fact]
  public async Task Execute_WhenWorkflowInactive_ThrowsDomainException()
  {
    var workflow = NewWorkflow();
    workflow.Deactivate();
    var activity = NewActivity(workflow, Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);

    await Assert.ThrowsAsync<DomainException>(
      () => NewExecuteHandler().Handle(
        new ExecuteActivityCommand(activity.Id.Value.ToString()), CancellationToken.None));
  }

  /// <summary>Atividade do workflow Harness e conduzida pela sessao do harness: o Portal nao a
  /// coloca na fila do worker, que rodaria um workflow sem grafo.</summary>
  [Fact]
  public async Task Execute_WhenWorkflowIsHarness_IsRefusedPointingToTheSession()
  {
    var workflow = WorkflowAggregate.Create("Harness", "d", EWorkflowType.Simple, EWorkflowContext.General, Guid.NewGuid());
    var activity = NewActivity(workflow, Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);

    var ex = await Assert.ThrowsAsync<DomainException>(
      () => NewExecuteHandler().Handle(
        new ExecuteActivityCommand(activity.Id.Value.ToString()), CancellationToken.None));

    Assert.Contains("harness", ex.Message);
  }

  [Fact]
  public async Task Execute_WithProjectsButNoUser_ThrowsDomainException()
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    var request = new ExecuteActivityRequest(Projects: new List<string> { "Alpha" });

    await Assert.ThrowsAsync<DomainException>(
      () => NewExecuteHandler().Handle(
        new ExecuteActivityCommand(activity.Id.Value.ToString(), request), CancellationToken.None));
  }

  // ---------- ListActivitiesQueryHandler ----------

  private ListActivitiesQueryHandler NewListHandler()
  {
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.All);
    return new(_activities, _projects, _subProjects, _workflows, _executions, _currentUser, _users);
  }

  [Fact]
  public async Task List_PreencheONomeDeQuemExecutouAUltimaExecucao()
  {
    var workflow = NewWorkflow();
    var project = NewProject();
    var executorId = Guid.NewGuid();
    var activity = NewActivity(workflow, project.Id.Value);
    activity.RegisterExecution(Guid.NewGuid(), EExecutionStatus.Running, DateTime.UtcNow, null, executorId);

    StubList(activity);
    _projects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate> { project });
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SubProjectAggregate>)new List<SubProjectAggregate>());
    _workflows.FindAsync(Arg.Any<ISpecification<WorkflowAggregate>>(), Arg.Any<CancellationToken>())
      .Returns(new List<WorkflowAggregate> { workflow });
    _users.GetByIdAsync(new UserId(executorId), Arg.Any<CancellationToken>())
      .Returns(UserWithSquad(project.Id.Value, null));

    var result = await NewListHandler().Handle(new ListActivitiesQuery(), CancellationToken.None);

    Assert.Equal("Dev", Assert.Single(result.Items).ExecutorName);
  }

  private void StubList(ActivityAggregate activity, int total = 1)
    => _activities.ListAsync(
        Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(),
        Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IReadOnlyCollection<Guid>?>(),
        Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(((IReadOnlyList<ActivityAggregate>)new List<ActivityAggregate> { activity }, total));

  [Fact]
  public async Task List_HappyPath_HydratesNamesAndProgress()
  {
    var workflow = NewWorkflow();
    var project = NewProject();
    var sub = project.AddSubProject("Worker", "Worker", "d", null, null, Guid.NewGuid());
    var activity = NewActivity(workflow, project.Id.Value, new[] { sub.Id.Value });
    activity.RegisterExecution(Guid.NewGuid(), EExecutionStatus.Running, DateTime.UtcNow, null, Guid.NewGuid());

    var execution = NewExecution();
    execution.StartStepRun(null, "AgentA", 1);
    execution.StartStepRun(null, "AgentB", 2);
    execution.EndStepRun(null, "AgentA", 1);

    StubList(activity);
    _projects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate> { project });
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SubProjectAggregate>)
        new List<SubProjectAggregate> { sub });
    _workflows.FindAsync(Arg.Any<ISpecification<WorkflowAggregate>>(), Arg.Any<CancellationToken>())
      .Returns(new List<WorkflowAggregate> { workflow });
    _executions.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);

    var result = await NewListHandler().Handle(new ListActivitiesQuery(Page: 2, PageSize: 10), CancellationToken.None);

    Assert.Equal(1, result.Total);
    Assert.Equal(2, result.Page);
    Assert.Equal(10, result.PageSize);
    var dto = Assert.Single(result.Items);
    Assert.Equal(project.Name, dto.ProjectName);
    Assert.Equal(workflow.Name, dto.WorkflowName);
    Assert.Equal("Worker", dto.SubProjectNames![0]);
    Assert.Equal(1, dto.StepsDone);
    Assert.Equal(2, dto.StepsTotal);
    Assert.Equal("Running", dto.LastExecutionStatus);
  }

  [Fact]
  public async Task List_WithoutExecutionAndUnknownCatalogs_LeavesNamesAndProgressNull()
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid()); // sem execucao, projeto desconhecido
    StubList(activity);
    _projects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate>());
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SubProjectAggregate>)
        new List<SubProjectAggregate>());
    _workflows.FindAsync(Arg.Any<ISpecification<WorkflowAggregate>>(), Arg.Any<CancellationToken>())
      .Returns(new List<WorkflowAggregate>());

    var result = await NewListHandler().Handle(new ListActivitiesQuery(), CancellationToken.None);

    var dto = Assert.Single(result.Items);
    Assert.Null(dto.ProjectName);
    Assert.Null(dto.WorkflowName);
    Assert.Null(dto.SubProjectNames);
    Assert.Null(dto.StepsDone);
    Assert.Null(dto.StepsTotal);
    await _executions.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task List_SomaOConsumoDeTodasAsExecucoesDaAtividade()
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    StubList(activity);
    _projects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate>());
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SubProjectAggregate>)new List<SubProjectAggregate>());
    _workflows.FindAsync(Arg.Any<ISpecification<WorkflowAggregate>>(), Arg.Any<CancellationToken>())
      .Returns(new List<WorkflowAggregate>());
    var id = activity.Id.Value;
    _executions.GetUsageByActivitiesAsync(
        Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(id)), Arg.Any<CancellationToken>())
      .Returns(new Dictionary<Guid, Domain.Aggregates.Workflow.ActivityUsageSummary>
      {
        [id] = new(id, 3, 150_000, 1.25m, CostNotReportedSteps: 2, TokensNotMeasuredSteps: 1, TokensEstimatedSteps: 4),
      });

    var dto = Assert.Single((await NewListHandler().Handle(new ListActivitiesQuery(), CancellationToken.None)).Items);

    Assert.Equal(150_000, dto.TotalTokens);
    Assert.Equal(1.25m, dto.TotalCostUsd);
    Assert.Equal(3, dto.ExecutionCount);
    Assert.False(dto.CostReported);
    Assert.Equal(1, dto.TokensNotMeasuredSteps);
    Assert.Equal(4, dto.TokensEstimatedSteps);
  }

  [Fact]
  public async Task List_AtividadeSemExecucao_ConsumoZeroComContagemZero()
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    StubList(activity);
    _projects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate>());
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SubProjectAggregate>)new List<SubProjectAggregate>());
    _workflows.FindAsync(Arg.Any<ISpecification<WorkflowAggregate>>(), Arg.Any<CancellationToken>())
      .Returns(new List<WorkflowAggregate>());
    _executions.GetUsageByActivitiesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
      .Returns(new Dictionary<Guid, Domain.Aggregates.Workflow.ActivityUsageSummary>());

    var dto = Assert.Single((await NewListHandler().Handle(new ListActivitiesQuery(), CancellationToken.None)).Items);

    Assert.Equal(0, dto.TotalTokens);
    Assert.Equal(0m, dto.TotalCostUsd);
    Assert.Equal(0, dto.ExecutionCount);
    Assert.True(dto.CostReported);
    Assert.Equal(0, dto.TokensNotMeasuredSteps);
  }

  [Fact]
  public async Task List_AppliesProjectScope_IgnoringProjectIdParam()
  {
    var allowedProject = Guid.NewGuid();
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.Of(new[] { allowedProject }));
    _activities.ListAsync(
        Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(),
        Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IReadOnlyCollection<Guid>?>(),
        Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(((IReadOnlyList<ActivityAggregate>)new List<ActivityAggregate>(), 0));
    _projects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate>());
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SubProjectAggregate>)new List<SubProjectAggregate>());
    _workflows.FindAsync(Arg.Any<ISpecification<WorkflowAggregate>>(), Arg.Any<CancellationToken>())
      .Returns(new List<WorkflowAggregate>());

    // O request tenta forcar um projeto arbitrario; o handler ignora o param e
    // usa o escopo derivado do servidor (nao burlavel).
    await new ListActivitiesQueryHandler(_activities, _projects, _subProjects, _workflows, _executions, _currentUser, _users)
      .Handle(new ListActivitiesQuery(ProjectId: Guid.NewGuid().ToString()), CancellationToken.None);

    await _activities.Received(1).ListAsync(
      Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(),
      Arg.Is<string?>(p => p == null),
      Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<int>(),
      Arg.Is<IReadOnlyCollection<Guid>?>(s => s != null && s.Count == 1 && s.Contains(allowedProject)),
      Arg.Is<IReadOnlyCollection<Guid>?>(sq => sq == null),
      Arg.Any<CancellationToken>());
  }

  // ---------- GetActivityByIdQueryHandler ----------

  private GetActivityByIdQueryHandler NewGetByIdHandler()
    => new(_activities, _projects, _subProjects, _workflows, _currentUser, _executions);

  [Fact]
  public async Task GetById_HappyPath_ReturnsHydratedDto()
  {
    var workflow = NewWorkflow();
    var project = NewProject();
    var sub = project.AddSubProject("Worker", "Worker", "d", null, null, Guid.NewGuid());
    var activity = NewActivity(workflow, project.Id.Value, new[] { sub.Id.Value });
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SubProjectAggregate>)
        new List<SubProjectAggregate> { sub });

    var dto = await NewGetByIdHandler().Handle(
      new GetActivityByIdQuery(activity.Id.Value.ToString()), CancellationToken.None);

    Assert.Equal(activity.Id.Value.ToString(), dto.Id);
    Assert.Equal(project.Name, dto.ProjectName);
    Assert.Equal(workflow.Name, dto.WorkflowName);
    Assert.Equal("Worker", dto.SubProjectNames![0]);
  }

  [Fact]
  public async Task GetById_TrazOConsumoSomadoDasExecucoes()
  {
    var workflow = NewWorkflow();
    var project = NewProject();
    var activity = NewActivity(workflow, project.Id.Value);
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SubProjectAggregate>)new List<SubProjectAggregate>());
    var id = activity.Id.Value;
    _executions.GetUsageByActivitiesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
      .Returns(new Dictionary<Guid, Domain.Aggregates.Workflow.ActivityUsageSummary>
      {
        [id] = new(id, 2, 9_000, 0m, 0, 0, 0),
      });

    var dto = await NewGetByIdHandler().Handle(new GetActivityByIdQuery(id.ToString()), CancellationToken.None);

    Assert.Equal(9_000, dto.TotalTokens);
    Assert.Equal(2, dto.ExecutionCount);
    Assert.True(dto.CostReported);
  }

  [Fact]
  public async Task GetById_WhenProjectAndWorkflowUnresolved_ReturnsNullNames()
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns((ProjectAggregate?)null);
    _projects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate>());
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns((WorkflowAggregate?)null);
    _workflows.FindAsync(Arg.Any<ISpecification<WorkflowAggregate>>(), Arg.Any<CancellationToken>())
      .Returns(new List<WorkflowAggregate>());
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SubProjectAggregate>)
        new List<SubProjectAggregate>());

    var dto = await NewGetByIdHandler().Handle(
      new GetActivityByIdQuery(activity.Id.Value.ToString()), CancellationToken.None);

    Assert.Null(dto.ProjectName);
    Assert.Null(dto.WorkflowName);
    Assert.Null(dto.SubProjectNames);
  }

  [Fact]
  public async Task GetById_WithInvalidId_ThrowsDomainException()
  {
    await Assert.ThrowsAsync<DomainException>(
      () => NewGetByIdHandler().Handle(new GetActivityByIdQuery("nao-guid"), CancellationToken.None));
  }

  [Fact]
  public async Task GetById_WhenActivityNotFound_ThrowsDomainException()
  {
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns((ActivityAggregate?)null);

    await Assert.ThrowsAsync<DomainException>(
      () => NewGetByIdHandler().Handle(new GetActivityByIdQuery(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  // ---------- GetActivitiesSummaryQueryHandler ----------

  [Fact]
  public async Task Summary_MapsRepositoryCountsToDto()
  {
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.All);
    _activities.GetStatusCountsAsync(
        Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(),
        Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(new ActivityStatusCounts(10, 3, 2, 4, 1, 5));
    var handler = new GetActivitiesSummaryQueryHandler(_activities, _currentUser);

    var dto = await handler.Handle(new GetActivitiesSummaryQuery(), CancellationToken.None);

    Assert.Equal(10, dto.Total);
    Assert.Equal(3, dto.Pending);
    Assert.Equal(2, dto.Running);
    Assert.Equal(4, dto.Completed);
    Assert.Equal(1, dto.Failed);
    Assert.Equal(5, dto.Inactive);
  }

  private static UserAggregate UserWithSquad(Guid projectId, Guid? squadId)
  {
    var membership = UserMembership.Create(new ProjectId(projectId), "dev@totvs.com.br", null, null, "Dev");
    if (squadId is Guid s) membership.SetSquads(new[] { new SquadId(s) });
    return UserAggregate.CreateWithMembership(membership);
  }

  private void StubRestrictedSquadScope(params Guid[] squadIds)
  {
    _currentUser.GetSquadScopeAsync(Arg.Any<CancellationToken>())
      .Returns(Task.FromResult<IReadOnlyCollection<Guid>?>(squadIds));
    _currentUser.GetSquadViewScopeAsync(Arg.Any<CancellationToken>())
      .Returns(Task.FromResult<IReadOnlyCollection<Guid>?>(squadIds));
  }

  /// <summary>RIC-181: toda atividade nasce com a squad do criador (membership do
  /// projeto da atividade) e com o criador como responsavel.</summary>
  [Fact]
  public async Task Create_AssignsCreatorSquadFromProjectMembership()
  {
    var workflow = NewWorkflow();
    var project = NewProject();
    var squadId = Guid.NewGuid();
    var creator = Guid.NewGuid();
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
      .Returns(UserWithSquad(project.Id.Value, squadId));

    var dto = await NewCreateHandler().Handle(
      new CreateActivityCommand(CreateReq(workflow, project), creator), CancellationToken.None);

    Assert.Equal(squadId.ToString(), dto.SquadId);
    Assert.Equal(creator.ToString(), dto.UserId);
    await _activities.Received(1).AddAsync(
      Arg.Is<ActivityAggregate>(a => a.SquadId == squadId && a.UserId == creator),
      Arg.Any<CancellationToken>());
  }

  /// <summary>RIC-181 regra dura: perfil restrito sem squad no projeto nao cria
  /// atividade (senao ela nasceria invisivel ate para o proprio criador).</summary>
  [Fact]
  public async Task Create_WhenRestrictedCreatorHasNoSquad_ThrowsDomainException()
  {
    var workflow = NewWorkflow();
    var project = NewProject();
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
      .Returns(UserWithSquad(project.Id.Value, null));
    StubRestrictedSquadScope();

    await Assert.ThrowsAsync<DomainException>(
      () => NewCreateHandler().Handle(
        new CreateActivityCommand(CreateReq(workflow, project), Guid.NewGuid()), CancellationToken.None));
    await _activities.DidNotReceive().AddAsync(Arg.Any<ActivityAggregate>(), Arg.Any<CancellationToken>());
  }

  /// <summary>RIC-181: para perfil restrito o corte "apenas as proprias" (CreatedBy)
  /// e substituido pelo escopo da squad, repassado ao repositorio.</summary>
  [Fact]
  public async Task List_WhenRestricted_ReplacesCreatedByWithSquadScope()
  {
    var squadId = Guid.NewGuid();
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.All);
    StubRestrictedSquadScope(squadId);
    _activities.ListAsync(
        Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(),
        Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IReadOnlyCollection<Guid>?>(),
        Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(((IReadOnlyList<ActivityAggregate>)new List<ActivityAggregate>(), 0));
    _projects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate>());
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SubProjectAggregate>)new List<SubProjectAggregate>());
    _workflows.FindAsync(Arg.Any<ISpecification<WorkflowAggregate>>(), Arg.Any<CancellationToken>())
      .Returns(new List<WorkflowAggregate>());

    await new ListActivitiesQueryHandler(_activities, _projects, _subProjects, _workflows, _executions, _currentUser, _users)
      .Handle(new ListActivitiesQuery(CreatedBy: Guid.NewGuid().ToString()), CancellationToken.None);

    await _activities.Received(1).ListAsync(
      Arg.Any<string?>(), Arg.Any<string?>(),
      Arg.Is<string?>(c => c == null),
      Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<int>(),
      Arg.Any<IReadOnlyCollection<Guid>?>(),
      Arg.Is<IReadOnlyCollection<Guid>?>(sq => sq != null && sq.Count == 1 && sq.Contains(squadId)),
      Arg.Any<CancellationToken>());
  }

  /// <summary>RIC-181: atividade de outra squad (ou sem squad) e mascarada como
  /// nao-encontrada para o perfil restrito.</summary>
  [Fact]
  public async Task GetById_WhenRestrictedFromAnotherSquad_ThrowsDomainException()
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    StubRestrictedSquadScope(Guid.NewGuid());

    await Assert.ThrowsAsync<DomainException>(
      () => NewGetByIdHandler().Handle(
        new GetActivityByIdQuery(activity.Id.Value.ToString()), CancellationToken.None));
  }

  [Fact]
  public async Task GetById_WhenRestrictedSameSquad_ReturnsDto()
  {
    var workflow = NewWorkflow();
    var project = NewProject();
    var squadId = Guid.NewGuid();
    var activity = NewActivity(workflow, project.Id.Value);
    activity.AssignOwnership(Guid.NewGuid(), squadId, Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SubProjectAggregate>)new List<SubProjectAggregate>());
    StubRestrictedSquadScope(squadId);

    var dto = await NewGetByIdHandler().Handle(
      new GetActivityByIdQuery(activity.Id.Value.ToString()), CancellationToken.None);

    Assert.Equal(squadId.ToString(), dto.SquadId);
  }

  [Fact]
  public async Task Execute_WhenRestrictedFromAnotherSquad_ThrowsDomainException()
  {
    var workflow = NewWorkflow();
    var activity = NewActivity(workflow, Guid.NewGuid());
    _activities.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _workflows.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    StubRestrictedSquadScope(Guid.NewGuid());

    await Assert.ThrowsAsync<DomainException>(
      () => NewExecuteHandler().Handle(
        new ExecuteActivityCommand(activity.Id.Value.ToString()), CancellationToken.None));
    await _executions.DidNotReceive().AddAsync(
      Arg.Any<WorkflowExecutionAggregate>(), Arg.Any<CancellationToken>());
  }
}
