using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.Commands.Executions;
using PeopleBudget.Orchestrator.Domain.Aggregates.Activity;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
// Alias do aggregate para nao referenciar o tipo Workflow sem qualificar.
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Executions;

// Cobre o registro de execucao apenas-tracking (hook Python): guardas de
// entrada, gate de autorizacao multitenant, fallbacks de projeto/workflow,
// snapshot do plano e auditoria.
public class RegisterExecutionTrackingCommandHandlerTests
{
  private readonly IWorkflowExecutionRepository _repo = Substitute.For<IWorkflowExecutionRepository>();
  private readonly IActivityRepository _activityRepo = Substitute.For<IActivityRepository>();
  private readonly IProjectRepository _projectRepo = Substitute.For<IProjectRepository>();
  private readonly IUserRepository _userRepo = Substitute.For<IUserRepository>();
  private readonly IWorkflowRepository _workflowRepo = Substitute.For<IWorkflowRepository>();
  private readonly IAuditLogService _auditLog = Substitute.For<IAuditLogService>();

  private RegisterExecutionTrackingCommandHandler NewHandler()
    => new(_repo, _activityRepo, _projectRepo, _userRepo, _workflowRepo, _auditLog);

  private static Activity NewActivity(Guid projectId, WorkflowId workflowId)
    => Activity.Create("DRH-1", "Titulo", "desc", "S1", workflowId, projectId, null, Guid.NewGuid(), 3m);

  [Fact]
  public async Task Register_WhenActivityIdEmpty_ThrowsArgumentException()
  {
    var handler = NewHandler();

    await Assert.ThrowsAsync<ArgumentException>(
      () => handler.Handle(new RegisterExecutionTrackingCommand(Guid.Empty), CancellationToken.None));
  }

  [Fact]
  public async Task Register_WhenActivityMissing_ThrowsActivityNotFound()
  {
    _activityRepo.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns((Activity?)null);
    var handler = NewHandler();

    await Assert.ThrowsAsync<ActivityNotFoundException>(
      () => handler.Handle(new RegisterExecutionTrackingCommand(Guid.NewGuid()), CancellationToken.None));
  }

  [Fact]
  public async Task Register_HappyPath_CreatesExecutionSnapshotsPlanAndAudits()
  {
    var projectId = Guid.NewGuid();
    var workflowId = new WorkflowId(Guid.NewGuid());
    var activity = NewActivity(projectId, workflowId);
    _activityRepo.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);

    var project = Project.Create("HR-PEOPLEBUDGET", "hr", "d", Guid.NewGuid());
    _projectRepo.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);

    var actorGuid = Guid.NewGuid();
    var user = User.CreateWithMembership(
      UserProjectMembership.Create(new ProjectId(projectId), "actor@x", null, null, "Actor"));
    _userRepo.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

    var workflow = WorkflowAggregate.Create("Basico", "d", EWorkflowType.Simple, EWorkflowContext.General, Guid.NewGuid());
    workflow.AddStep(new AgentId(Guid.NewGuid()), "ProductOwner", 1, requiresApproval: true);
    workflow.AddStep(new AgentId(Guid.NewGuid()), "ExpertDeveloper", 2);
    _workflowRepo.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);

    var handler = NewHandler();
    var dto = await handler.Handle(
      new RegisterExecutionTrackingCommand(activity.Id.Value, DateTime.UtcNow, actorGuid.ToString(), "actor@x"),
      CancellationToken.None);

    Assert.Equal("DRH-1 - Titulo", dto.ActivityName);
    Assert.Equal("HR-PEOPLEBUDGET", dto.ProjectName);
    Assert.Equal("Basico", dto.WorkflowName);
    Assert.Equal(2, dto.PlannedSteps!.Count);
    await _repo.Received(1).AddAsync(Arg.Any<WorkflowExecution>(), Arg.Any<CancellationToken>());
    await _activityRepo.Received(1).UpdateAsync(activity, Arg.Any<CancellationToken>());
    await _auditLog.Received(1).RecordAsync(
      AuditAction.WorkflowActivityStarted, Arg.Any<string>(), Arg.Any<string>(),
      Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<IReadOnlyDictionary<string, string>?>(),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Register_WhenActorHasNoMembership_ThrowsNotAuthorized()
  {
    var projectId = Guid.NewGuid();
    var activity = NewActivity(projectId, new WorkflowId(Guid.NewGuid()));
    _activityRepo.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _projectRepo.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>())
      .Returns(Project.Create("P", "p", "d", Guid.NewGuid()));
    // Ator existe mas sem vinculo no projeto -> MembershipByProject nulo.
    _userRepo.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns((User?)null);
    var handler = NewHandler();

    await Assert.ThrowsAsync<UserNotAuthorizedForProjectException>(
      () => handler.Handle(
        new RegisterExecutionTrackingCommand(activity.Id.Value, null, Guid.NewGuid().ToString(), "a@x"),
        CancellationToken.None));
  }

  [Fact]
  public async Task Register_WhenActorMembershipInactive_ThrowsNotAuthorized()
  {
    var projectId = Guid.NewGuid();
    var activity = NewActivity(projectId, new WorkflowId(Guid.NewGuid()));
    _activityRepo.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    _projectRepo.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>())
      .Returns(Project.Create("P", "p", "d", Guid.NewGuid()));
    var membership = UserProjectMembership.Create(new ProjectId(projectId), "a@x", null, null, "A");
    membership.Deactivate();
    _userRepo.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
      .Returns(User.CreateWithMembership(membership));
    var handler = NewHandler();

    await Assert.ThrowsAsync<UserNotAuthorizedForProjectException>(
      () => handler.Handle(
        new RegisterExecutionTrackingCommand(activity.Id.Value, null, Guid.NewGuid().ToString(), "a@x"),
        CancellationToken.None));
  }

  [Fact]
  public async Task Register_WithProjectFallbackNoActorAndUnknownWorkflow_UsesSystemActor()
  {
    var project = Project.Create("HR-PEOPLEBUDGET", "hr", "d", Guid.NewGuid());
    var activity = NewActivity(project.Id.Value, new WorkflowId(Guid.NewGuid()));
    _activityRepo.GetByIdAsync(Arg.Any<ActivityId>(), Arg.Any<CancellationToken>()).Returns(activity);
    // Lookup direto do projeto falha -> fallback via GetAllAsync (match por valor do Guid).
    _projectRepo.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns((Project?)null);
    _projectRepo.GetAllAsync(Arg.Any<CancellationToken>()).Returns(new List<Project> { project });
    // Workflow nao encontrado nem no lookup direto nem no fallback -> "unknown".
    _workflowRepo.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns((WorkflowAggregate?)null);
    _workflowRepo.FindAsync(Arg.Any<ISpecification<WorkflowAggregate>>(), Arg.Any<CancellationToken>())
      .Returns(new List<WorkflowAggregate>());
    var handler = NewHandler();

    // ActorUserId nulo -> gate de autorizacao ignorado (sem lookup de user).
    var dto = await handler.Handle(
      new RegisterExecutionTrackingCommand(activity.Id.Value), CancellationToken.None);

    Assert.Equal("HR-PEOPLEBUDGET", dto.ProjectName);
    Assert.Equal("unknown", dto.WorkflowName);
    Assert.Empty(dto.PlannedSteps!);
    await _userRepo.DidNotReceive().GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>());
    // Ator de sistema (orchestrator) quando o hook nao envia identidade.
    await _auditLog.Received(1).RecordAsync(
      AuditAction.WorkflowActivityStarted, "orchestrator", "orchestrator@system",
      Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<IReadOnlyDictionary<string, string>?>(),
      Arg.Any<CancellationToken>());
  }
}
