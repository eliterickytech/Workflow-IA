using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Interfaces.Activities;
using PeopleBudget.Orchestrator.Application.Interfaces.Workflow;
using PeopleBudget.Orchestrator.Application.Commands.Executions;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Executions;

// Cobre Start/Resume/Approve/SetProject/SetStepRunSubProject: happy path,
// ramos condicionais (workflow default, userId nulo, aprovado x rejeitado,
// nome em branco) e guardas not-found.
public class ExecutionCommandHandlersTests
{
  private readonly IWorkflowExecutor _executor = Substitute.For<IWorkflowExecutor>();
  private readonly IActivityExecutionSync _activitySync = Substitute.For<IActivityExecutionSync>();
  private readonly IWorkflowExecutionRepository _execRepo = Substitute.For<IWorkflowExecutionRepository>();
  private readonly IExecutionGateRepository _gateRepo = Substitute.For<IExecutionGateRepository>();
  private readonly IProjectRepository _projectRepo = Substitute.For<IProjectRepository>();
  private readonly ISubProjectRepository _subProjectRepo = Substitute.For<ISubProjectRepository>();
  private readonly PeopleBudget.Orchestrator.Application.Interfaces.Cli.ILlmProviderReadinessService _readiness
    = Substitute.For<PeopleBudget.Orchestrator.Application.Interfaces.Cli.ILlmProviderReadinessService>();

  private static WorkflowExecution RunningExecution()
    => WorkflowExecution.Start(new WorkflowId(Guid.NewGuid()), "S1", "DRH-1 - Titulo", "ctx", new List<string>());

  [Fact]
  public async Task ApproveLegacyStepEndpointAdvancesWithoutRepeatingTheFinishedDeveloper()
  {
    var workflow = Workflow.Create("Backend", "", Domain.Enums.EWorkflowType.Simple, Domain.Enums.EWorkflowContext.Backend, Guid.NewGuid());
    workflow.AddStep(AgentId.CreateNew(), "ExpertDeveloper", 4);
    workflow.AddStep(AgentId.CreateNew(), "CodeReviewer", 5);
    workflow.RequireHumanHandoffs();
    var execution = WorkflowExecution.Start(workflow.Id, "s", "DRH-1", []);
    execution.StartStepRun(null, "ExpertDeveloper", 4);
    execution.EndStepRun(null, "ExpertDeveloper", 4);
    execution.AwaitApproval("Pendencias tecnicas", 4);
    var workflows = Substitute.For<IWorkflowRepository>();
    workflows.GetByIdAsync(workflow.Id, Arg.Any<CancellationToken>()).Returns(workflow);
    _execRepo.GetByIdAsync(execution.Id, Arg.Any<CancellationToken>()).Returns(execution);
    _gateRepo.ListByExecutionAsync(execution.Id, Arg.Any<CancellationToken>()).Returns(Array.Empty<ExecutionGate>());
    var user = Substitute.For<PeopleBudget.Orchestrator.Application.Interfaces.ICurrentUserService>();
    user.IsAuthenticated.Returns(true);
    user.UserId.Returns(Guid.NewGuid());
    var handler = new ApproveExecutionStepCommandHandler(_execRepo, _gateRepo, _activitySync,
      NullLogger<ApproveExecutionStepCommandHandler>.Instance, user, workflows);
    await handler.Handle(new(execution.Id.ToString(), 4, true, "Prosseguir"), default);
    Assert.Equal(new[] { 5 }, execution.AwaitingStepOrders);
    Assert.Single(execution.StepRuns);
    await _execRepo.DidNotReceive().AddAsync(Arg.Any<WorkflowExecution>(), Arg.Any<CancellationToken>());
  }

  private void StubExecutorExecute(WorkflowExecution execution)
    => _executor.ExecuteAsync(
        Arg.Any<WorkflowId>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
        Arg.Any<List<string>>(), Arg.Any<UserId?>(), Arg.Any<Guid?>(), Arg.Any<Guid?>(),
        Arg.Any<string?>(), Arg.Any<Guid?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(execution);

  // ---- StartWorkflowExecutionCommandHandler ----

  [Fact]
  public async Task Start_WithoutWorkflowId_UsesChatDevelopmentDefault()
  {
    var execution = RunningExecution();
    StubExecutorExecute(execution);
    var handler = new StartWorkflowExecutionCommandHandler(_executor, _readiness);

    var dto = await handler.Handle(new StartWorkflowExecutionCommand(new StartExecutionRequest()), CancellationToken.None);

    Assert.Equal(execution.Id.ToString(), dto.Id);
    // Ramo do default: WorkflowId nulo -> workflow de chat/desenvolvimento e userId nulo.
    await _executor.Received(1).ExecuteAsync(
      Arg.Is<WorkflowId>(w => w == WorkflowId.FromString(StartWorkflowExecutionCommandHandler.ChatDevelopmentWorkflowId)),
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<List<string>>(),
      Arg.Is<UserId?>(u => u == null), Arg.Any<Guid?>(), Arg.Any<Guid?>(), Arg.Any<string?>(),
      Arg.Any<Guid?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Start_WithExplicitWorkflowAndUser_PassesThemToExecutor()
  {
    var execution = RunningExecution();
    StubExecutorExecute(execution);
    var handler = new StartWorkflowExecutionCommandHandler(_executor, _readiness);
    var wfId = Guid.NewGuid();
    var userId = Guid.NewGuid();
    var req = new StartExecutionRequest(
      WorkflowId: wfId.ToString(), Sprint: "S", Activity: "A", Projects: new List<string> { "P" },
      Context: "c", UserId: userId.ToString());

    _ = await handler.Handle(new StartWorkflowExecutionCommand(req), CancellationToken.None);

    // Ramo explicito: WorkflowId/UserId fornecidos sao repassados sem cair no default.
    await _executor.Received(1).ExecuteAsync(
      Arg.Is<WorkflowId>(w => w.Value == wfId),
      "S", "A", "c", Arg.Any<List<string>>(),
      Arg.Is<UserId?>(u => u != null && u.Value == userId),
      Arg.Any<Guid?>(), Arg.Any<Guid?>(), Arg.Any<string?>(), Arg.Any<Guid?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
  }

  // ---- ResumeWorkflowExecutionCommandHandler ----

  [Fact]
  public async Task Resume_ReturnsResumedExecutionDto()
  {
    var execution = RunningExecution();
    _executor.ResumeAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var handler = new ResumeWorkflowExecutionCommandHandler(_executor);

    var dto = await handler.Handle(new ResumeWorkflowExecutionCommand(execution.Id.ToString()), CancellationToken.None);

    Assert.Equal(execution.Id.ToString(), dto.Id);
    await _executor.Received(1).ResumeAsync(execution.Id, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Resume_WithInvalidGuid_ThrowsFormatException()
  {
    var handler = new ResumeWorkflowExecutionCommandHandler(_executor);

    await Assert.ThrowsAsync<FormatException>(
      () => handler.Handle(new ResumeWorkflowExecutionCommand("not-a-guid"), CancellationToken.None));
  }

  // ---- ApproveExecutionStepCommandHandler ----

  /// <summary>RIC-141. A janela e real: a tela pinta o gate do step 3, o worker
  /// avanca, e o clique que chega depois cairia no step 4 — que o operador nunca
  /// viu. O <c>stepOrder</c> ja vinha no corpo da requisicao e era ignorado.</summary>
  [Fact]
  public async Task Approve_WhenExecutionAlreadyMovedOn_RefusesInsteadOfDecidingBlindly()
  {
    var execution = RunningExecution();
    execution.StartStepRun(null, "PO", 3);
    execution.StartStepRun(null, "Dev", 4);
    execution.AwaitApproval("pausa");
    _execRepo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var handler = new ApproveExecutionStepCommandHandler(
      _execRepo, _gateRepo, _activitySync, NullLogger<ApproveExecutionStepCommandHandler>.Instance);

    var ex = await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
      new ApproveExecutionStepCommand(execution.Id.ToString(), 3, true, "ok"), CancellationToken.None));

    Assert.Contains("step 4", ex.Message);
    await _execRepo.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
  }

  [Fact]
  public async Task Approve_WhenStepOrderMatchesCurrentStep_Proceeds()
  {
    var execution = RunningExecution();
    execution.StartStepRun(null, "PO", 2);
    execution.AwaitApproval("pausa");
    _execRepo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var handler = new ApproveExecutionStepCommandHandler(
      _execRepo, _gateRepo, _activitySync, NullLogger<ApproveExecutionStepCommandHandler>.Instance);

    var dto = await handler.Handle(
      new ApproveExecutionStepCommand(execution.Id.ToString(), 2, true, "ok"), CancellationToken.None);

    Assert.Equal("Pending", dto.Status);
    await _execRepo.Received(1).UpdateAsync(execution, Arg.Any<CancellationToken>());
  }

  /// <summary>Omitir o step mantem o contrato antigo: decide sem conferir. Quebrar
  /// isso derrubaria qualquer chamada que ja existisse sem o campo.</summary>
  [Fact]
  public async Task Approve_WithoutStepOrder_KeepsDecidingWithoutChecking()
  {
    var execution = RunningExecution();
    execution.StartStepRun(null, "Dev", 9);
    execution.AwaitApproval("pausa");
    _execRepo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var handler = new ApproveExecutionStepCommandHandler(
      _execRepo, _gateRepo, _activitySync, NullLogger<ApproveExecutionStepCommandHandler>.Instance);

    var dto = await handler.Handle(
      new ApproveExecutionStepCommand(execution.Id.ToString(), null, true, "ok"), CancellationToken.None);

    Assert.Equal("Pending", dto.Status);
  }

  [Fact]
  public async Task Approve_WhenApprovedTrue_ApprovesUpdatesAndResumes()
  {
    var execution = RunningExecution();
    execution.AwaitApproval("pausa");
    _execRepo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var handler = new ApproveExecutionStepCommandHandler(_execRepo, _gateRepo, _activitySync, NullLogger<ApproveExecutionStepCommandHandler>.Instance);

    var dto = await handler.Handle(
      new ApproveExecutionStepCommand(execution.Id.ToString(), 1, true, "ok"), CancellationToken.None);

    Assert.Equal("Pending", dto.Status);
    await _execRepo.Received(1).UpdateAsync(execution, Arg.Any<CancellationToken>());
    await _executor.DidNotReceiveWithAnyArgs().ResumeAsync(default!, default!);
  }

  [Fact]
  public async Task Approve_WhenApprovedFalse_RejectsWithFeedback()
  {
    var execution = RunningExecution();
    _execRepo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var handler = new ApproveExecutionStepCommandHandler(_execRepo, _gateRepo, _activitySync, NullLogger<ApproveExecutionStepCommandHandler>.Instance);

    var dto = await handler.Handle(
      new ApproveExecutionStepCommand(execution.Id.ToString(), 1, false, "reprovado"), CancellationToken.None);

    Assert.Equal("Rejected", dto.Status);
    Assert.Equal("reprovado", dto.ApprovalFeedback);
    await _execRepo.Received(1).UpdateAsync(execution, Arg.Any<CancellationToken>());
    await _executor.DidNotReceive().ResumeAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Approve_WhenApprovedFalseWithoutFeedback_UsesDefaultRejectionMessage()
  {
    var execution = RunningExecution();
    _execRepo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var handler = new ApproveExecutionStepCommandHandler(_execRepo, _gateRepo, _activitySync, NullLogger<ApproveExecutionStepCommandHandler>.Instance);

    var dto = await handler.Handle(
      new ApproveExecutionStepCommand(execution.Id.ToString(), 1, false, null), CancellationToken.None);

    // Ramo do ?? default quando feedback nulo.
    Assert.Equal("Rejected without feedback.", dto.ApprovalFeedback);
  }

  /// <summary>
  /// Regressao RIC-118: este handler atualizava a execucao e retornava sem
  /// nunca refletir o resultado em `Activity.LastExecution*`, entao a atividade
  /// ficava presa em "Aguardando aprovacao" enquanto a execucao ja estava
  /// rejeitada — cada tela mostrava um status diferente.
  /// </summary>
  [Fact]
  public async Task Approve_WhenApprovedFalse_SincronizaAAtividade()
  {
    var execution = RunningExecution();
    _execRepo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var handler = new ApproveExecutionStepCommandHandler(_execRepo, _gateRepo, _activitySync, NullLogger<ApproveExecutionStepCommandHandler>.Instance);

    await handler.Handle(
      new ApproveExecutionStepCommand(execution.Id.ToString(), 1, false, "reprovado"), CancellationToken.None);

    await _activitySync.Received(1).SyncAsync(execution, Arg.Any<CancellationToken>());
  }

  /// <summary>
  /// RIC-119: aprovar NAO executa nada — devolve a execucao para a fila e o worker retoma do
  /// ultimo step. Antes, o restante do workflow rodava dentro do request HTTP.
  /// </summary>
  [Fact]
  public async Task Approve_WhenApprovedTrue_DevolveAExecucaoParaAFila()
  {
    var execution = RunningExecution();
    execution.TryClaim("worker-1", DateTime.UtcNow);
    execution.AwaitApproval("pausa");
    _execRepo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var handler = new ApproveExecutionStepCommandHandler(_execRepo, _gateRepo, _activitySync, NullLogger<ApproveExecutionStepCommandHandler>.Instance);

    await handler.Handle(
      new ApproveExecutionStepCommand(execution.Id.ToString(), 1, true, "ok"), CancellationToken.None);

    Assert.True(execution.IsQueued);
    Assert.Null(execution.ClaimedBy);
    await _activitySync.Received(1).SyncAsync(execution, Arg.Any<CancellationToken>());
  }

  /// <summary>
  /// A posse tem que ser solta ao voltar para a fila. Dono e heartbeat velhos numa execucao que
  /// voltou a andar a tornariam elegivel para readocao — o worker a encerraria como interrompida
  /// enquanto ela ainda roda.
  /// </summary>
  [Fact]
  public async Task Approve_NaoDeixaPosseOrfa()
  {
    var execution = RunningExecution();
    execution.TryClaim("worker-1", DateTime.UtcNow.AddHours(-2));
    execution.AwaitApproval("pausa");
    _execRepo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);

    await new ApproveExecutionStepCommandHandler(_execRepo, _gateRepo, _activitySync, NullLogger<ApproveExecutionStepCommandHandler>.Instance).Handle(
      new ApproveExecutionStepCommand(execution.Id.ToString(), 1, true, null), CancellationToken.None);

    Assert.False(execution.IsClaimExpired(DateTime.UtcNow, TimeSpan.FromMinutes(5)));
  }

  [Fact]
  public async Task Approve_WhenExecutionMissing_ThrowsDomainException()
  {
    _execRepo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((WorkflowExecution?)null);
    var handler = new ApproveExecutionStepCommandHandler(_execRepo, _gateRepo, _activitySync, NullLogger<ApproveExecutionStepCommandHandler>.Instance);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new ApproveExecutionStepCommand(Guid.NewGuid().ToString(), 1, true, null), CancellationToken.None));
  }

  // ---- SetExecutionProjectCommandHandler ----

  [Fact]
  public async Task SetProject_WhenValid_AssignsProjectAndUpdates()
  {
    var execution = RunningExecution();
    _execRepo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var project = Project.Create("HR-PEOPLEBUDGET", "hr", "desc", Guid.NewGuid());
    _projectRepo.GetByNameAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(project);
    var handler = new SetExecutionProjectCommandHandler(_execRepo, _projectRepo);

    var dto = await handler.Handle(
      new SetExecutionProjectCommand(execution.Id, "HR-PEOPLEBUDGET"), CancellationToken.None);

    Assert.Equal(project.Id.Value.ToString(), dto.ProjectId);
    Assert.Equal("HR-PEOPLEBUDGET", dto.ProjectName);
    await _execRepo.Received(1).UpdateAsync(execution, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task SetProject_WhenExecutionMissing_ThrowsExecutionNotFound()
  {
    _execRepo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((WorkflowExecution?)null);
    var handler = new SetExecutionProjectCommandHandler(_execRepo, _projectRepo);

    await Assert.ThrowsAsync<ExecutionNotFoundException>(
      () => handler.Handle(new SetExecutionProjectCommand(Guid.NewGuid(), "X"), CancellationToken.None));
  }

  [Fact]
  public async Task SetProject_WhenProjectNameBlank_ThrowsArgumentException()
  {
    var execution = RunningExecution();
    _execRepo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var handler = new SetExecutionProjectCommandHandler(_execRepo, _projectRepo);

    await Assert.ThrowsAsync<ArgumentException>(
      () => handler.Handle(new SetExecutionProjectCommand(execution.Id, "  "), CancellationToken.None));
  }

  [Fact]
  public async Task SetProject_WhenProjectNotFound_ThrowsArgumentException()
  {
    var execution = RunningExecution();
    _execRepo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    _projectRepo.GetByNameAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((Project?)null);
    var handler = new SetExecutionProjectCommandHandler(_execRepo, _projectRepo);

    await Assert.ThrowsAsync<ArgumentException>(
      () => handler.Handle(new SetExecutionProjectCommand(execution.Id, "Unknown"), CancellationToken.None));
  }

  // ---- SetStepRunSubProjectCommandHandler ----

  [Fact]
  public async Task SetStepRunSubProject_WhenNamed_ResolvesAndAssigns()
  {
    var execution = RunningExecution();
    var run = execution.StartStepRun(Guid.NewGuid(), "ExpertDeveloper", 1);
    _execRepo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var sub = SubProject.Create("Worker", null, "desc", null, null, Guid.NewGuid());
    _subProjectRepo.GetByNameAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(sub);
    var handler = new SetStepRunSubProjectCommandHandler(_execRepo, _subProjectRepo);

    var dto = await handler.Handle(
      new SetStepRunSubProjectCommand(execution.Id, run.Id, "Worker"), CancellationToken.None);

    var stepRun = Assert.Single(dto.StepRuns!);
    Assert.Equal("Worker", stepRun.SubProjectName);
    Assert.Equal(sub.Id.Value.ToString(), stepRun.SubProjectId);
    await _execRepo.Received(1).UpdateAsync(execution, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task SetStepRunSubProject_WhenNameBlank_ClearsSubProject()
  {
    var execution = RunningExecution();
    var run = execution.StartStepRun(
      Guid.NewGuid(), "ExpertDeveloper", 1, subProjectId: Guid.NewGuid(), subProjectName: "Worker");
    _execRepo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var handler = new SetStepRunSubProjectCommandHandler(_execRepo, _subProjectRepo);

    var dto = await handler.Handle(
      new SetStepRunSubProjectCommand(execution.Id, run.Id, null), CancellationToken.None);

    // Ramo em que o nome vem vazio: limpa sem consultar o repositorio.
    var stepRun = Assert.Single(dto.StepRuns!);
    Assert.Null(stepRun.SubProjectName);
    Assert.Null(stepRun.SubProjectId);
    await _subProjectRepo.DidNotReceive().GetByNameAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task SetStepRunSubProject_WhenExecutionMissing_ThrowsDomainException()
  {
    _execRepo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((WorkflowExecution?)null);
    var handler = new SetStepRunSubProjectCommandHandler(_execRepo, _subProjectRepo);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new SetStepRunSubProjectCommand(Guid.NewGuid(), Guid.NewGuid(), "Worker"), CancellationToken.None));
  }

  [Fact]
  public async Task SetStepRunSubProject_WhenSubProjectNotFound_ThrowsDomainException()
  {
    var execution = RunningExecution();
    var run = execution.StartStepRun(Guid.NewGuid(), "ExpertDeveloper", 1);
    _execRepo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    _subProjectRepo.GetByNameAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((SubProject?)null);
    var handler = new SetStepRunSubProjectCommandHandler(_execRepo, _subProjectRepo);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new SetStepRunSubProjectCommand(execution.Id, run.Id, "Worker"), CancellationToken.None));
  }
}
