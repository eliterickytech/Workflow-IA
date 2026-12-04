using MediatR;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Commands.Executions;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Interfaces.Notifications;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Executions;

/// <summary>
/// Montagem do checklist obrigatorio a partir dos criterios de aceite da ISSUE (com a credencial do dono
/// da execucao), marcacao pelo agente e pelo sistema e a recusa de concluir com item pendente.
/// </summary>
public class ExecutionChecklistServiceTests
{
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public async Task SddSingleScopeDoesNotRequireTheOtherImplementerPlan(bool frontendOnly)
  {
    var order = frontendOnly ? 3 : 2;
    var agent = frontendOnly ? "FrontendSpecialist" : "ExpertDeveloper";
    var execution = Running("h2. Criterios de aceite\n* Campo na tela");
    var workflow = Workflow.Create("SDD", "", EWorkflowType.Simple, EWorkflowContext.General, Guid.NewGuid());
    workflow.AddStep(AgentId.CreateNew(), "RequirementsAnalyst", 1);
    workflow.AddStep(AgentId.CreateNew(), "ExpertDeveloper", 2);
    workflow.AddStep(AgentId.CreateNew(), "FrontendSpecialist", 3);
    execution.SnapshotPlan(workflow.Steps);
    execution.RequireHumanHandoffs();
    var service = Service();
    await service.EnsureAsync(execution.Id);
    var analyst = execution.StartStepRun(null, "RequirementsAnalyst", 1);
    execution.EndStepRun(null, "RequirementsAnalyst", 1);
    execution.AwaitHumanHandoff(new(1, analyst.Id, "RequirementsAnalyst", [order], 1, "Apenas um escopo", EStepVerdict.Delivered, "Validar escopo"));
    execution.Approve("Somente frontend", Guid.NewGuid());
    execution.Resume();
    var implementer = execution.StartStepRun(null, agent, order);
    await service.RegisterAgentWorkspaceAsync(execution.Id, order, implementer.Id, new("root", "repo", "repo", Issue, "artifacts", "logs"));
    var dto = (await service.EnsureAsync(execution.Id))!;
    Assert.Equal(agent, Assert.Single(dto.Stages!).AgentName);
    var stored = (await _checklists.GetByExecutionAsync(execution.Id))!;
    Assert.Equal(agent, Assert.Single(stored.AgentPlans).AgentName);
  }

  private const string Issue = "DRH-1";

  private readonly InMemoryChecklists _checklists = new();
  private readonly IWorkflowExecutionRepository _executions = Substitute.For<IWorkflowExecutionRepository>();
  private readonly IJiraIssueReader _jira = Substitute.For<IJiraIssueReader>();
  private readonly string _owner = Guid.NewGuid().ToString();

  private WorkflowExecution Running(string? description, string activity = $"{Issue} - Filtro")
  {
    var execution = WorkflowExecution.RegisterTracking(new WorkflowId(Guid.NewGuid()), Guid.NewGuid(), activity, "basic",
      DateTime.UtcNow, ownerUserId: _owner);
    _executions.GetByIdAsync(execution.Id, Arg.Any<CancellationToken>()).Returns(execution);
    _jira.GetIssueAsync(_owner, Issue, Arg.Any<CancellationToken>())
      .Returns(description is null ? null : new JiraIssueContext(Issue, "Filtro", null, null, description, []));
    return execution;
  }

  private ExecutionChecklistService Service() => new(_checklists, _executions, _jira);

  private WorkflowExecution WithStagePlan()
  {
    var execution = Running("h2. Criterios de aceite\n* Exportacao completa");
    var workflow = Workflow.Create("Backend", "", EWorkflowType.Simple, EWorkflowContext.Backend, Guid.NewGuid());
    workflow.AddStep(new AgentId(Guid.NewGuid()), "ExpertDeveloper", 4);
    workflow.AddStep(new AgentId(Guid.NewGuid()), "CodeReviewer", 8);
    workflow.AddStep(new AgentId(Guid.NewGuid()), "ProductOwnerFinal", 9);
    execution.SnapshotPlan(workflow.Steps);
    return execution;
  }

  [Fact]
  public async Task UnassessedItemsRemainPendingAndOnlyRecordedFailureTurnsRed()
  {
    var execution = WithStagePlan();
    var run = execution.StartStepRun(null, "ExpertDeveloper", 4);
    var service = Service();
    var initial = await service.EnsureAsync(execution.Id);
    Assert.All(initial!.Stages!.SelectMany(s => s.Items), item => Assert.Equal("Pending", item.Status));
    var failed = await service.CheckStageAsync(execution.Id, 4, run.Id, "branch", "Falha ao acessar a origem Git", false, succeeded: false);
    var branch = failed.Stages![0].Items.Single(i => i.Id == "branch");
    Assert.Equal("Failed", branch.Status);
    Assert.False(branch.Checked);
    Assert.NotNull(branch.CheckedAt);
    Assert.False(failed.Items.Single(i => i.Id == "branch").Checked);
    Assert.Equal(0, failed.Stages[0].CheckedCount);
    Assert.All(failed.Stages.SelectMany(s => s.Items).Where(i => i != branch), item => Assert.Equal("Pending", item.Status));
    var corrected = await service.CheckStageAsync(execution.Id, 4, run.Id, "branch", "Origem recuperada e branch criada", false);
    Assert.Equal("Succeeded", corrected.Stages![0].Items.Single(i => i.Id == "branch").Status);
    Assert.Equal(1, corrected.Stages[0].CheckedCount);
    var stored = await _checklists.GetByExecutionAsync(execution.Id);
    Assert.Equal(new[] { false, true }, stored!.StageEvidence.Select(e => e.Succeeded));
  }

  [Theory]
  [InlineData("diff-check")]
  [InlineData("mongo-review")]
  public async Task FailureCanBeReportedWithoutPassingPositiveValidation(string itemId)
  {
    var execution = WithStagePlan();
    var run = execution.StartStepRun(null, "ExpertDeveloper", 4);
    var service = Service();
    await service.CheckAsync(execution.Id, "ac-1", "Criterio atendido e comprovado no diff", "agent");
    var dto = await service.CheckStageAsync(execution.Id, 4, run.Id, itemId,
      "Nao foi possivel concluir a verificacao", false, succeeded: false);
    Assert.Equal("Failed", dto.Stages![0].Items.Single(i => i.Id == itemId).Status);
  }

  [Fact]
  public async Task ExplicitReviewFailureRemainsVisibleAfterAnEarlierAgentFailed()
  {
    var execution = WithStagePlan();
    execution.StartStepRun(null, "ExpertDeveloper", 4, DateTime.UtcNow.AddMinutes(-2));
    execution.EndStepRun(null, "ExpertDeveloper", 4, DateTime.UtcNow.AddMinutes(-1)).Failed = true;
    var run = execution.StartStepRun(null, "CodeReviewer", 8);
    var dto = await Service().CheckStageAsync(execution.Id, 8, run.Id, "scope-review",
      "Diff incompleto: desenvolvimento anterior tem pendencias", false, succeeded: false);
    Assert.Equal("Failed", dto.Stages![1].Items.Single(i => i.Id == "scope-review").Status);
    Assert.All(dto.Stages[1].Items.Where(i => i.Id != "scope-review"), item => Assert.Equal("Pending", item.Status));
  }

  [Fact]
  public async Task NewExecutionHasSixThreeThreeMandatoryItemsWithoutGreenReviewFromDeveloper()
  {
    var execution = WithStagePlan();
    var run = execution.StartStepRun(null, "ExpertDeveloper", 4);
    var service = Service();
    var dto = await service.CheckStageAsync(execution.Id, 4, run.Id, "branch", "DRH-1 de origin/master", false);
    Assert.Equal(1, dto.StagePolicyVersion);
    Assert.Equal(new[] { 6, 3, 3 }, dto.Stages!.Select(s => s.Items.Count));
    Assert.True(dto.Items.Single(i => i.Id == "branch").Checked);
    Assert.Equal(1, dto.Stages[0].CheckedCount);
    Assert.All(dto.Stages.Skip(1), stage => Assert.Equal(0, stage.CheckedCount));
    await Assert.ThrowsAsync<ExecutionChecklistPendingException>(() => service.EnsureStageCompleteAsync(execution.Id, 4));
  }

  [Fact]
  public async Task NewAttemptCannotInheritOrMarkPreviousAttempt()
  {
    var execution = WithStagePlan();
    var first = execution.StartStepRun(null, "ExpertDeveloper", 4);
    var service = Service();
    await service.CheckStageAsync(execution.Id, 4, first.Id, "branch", "Branch conferida no git", false);
    execution.EndStepRun(null, "ExpertDeveloper", 4);
    var next = execution.StartStepRun(null, "ExpertDeveloper", 4);
    var dto = await service.EnsureAsync(execution.Id);
    Assert.Equal(next.Id, dto!.Stages![0].StepRunId);
    Assert.Equal(0, dto.Stages[0].CheckedCount);
    await Assert.ThrowsAsync<DomainException>(() => service.CheckStageAsync(execution.Id, 4, first.Id, "branch", "Tentativa obsoleta", false));
  }

  [Fact]
  public async Task ANewDevelopmentAttemptInvalidatesOlderReviewEvidence()
  {
    var execution = WithStagePlan();
    execution.StartStepRun(null, "ExpertDeveloper", 4, DateTime.UtcNow.AddMinutes(-4));
    execution.EndStepRun(null, "ExpertDeveloper", 4, DateTime.UtcNow.AddMinutes(-3));
    var review = execution.StartStepRun(null, "CodeReviewer", 8, DateTime.UtcNow.AddMinutes(-2));
    var service = Service();
    await service.CheckStageAsync(execution.Id, 8, review.Id, "inline-comments", "Diff atual sem comentarios inline", false);
    execution.EndStepRun(null, "CodeReviewer", 8);
    execution.StartStepRun(null, "ExpertDeveloper", 4);
    var dto = await service.EnsureAsync(execution.Id);
    Assert.Equal(0, dto!.Stages![1].CheckedCount);
  }

  [Fact]
  public async Task DeveloperCannotMarkReviewAndPlanningRequiresOnlyAcceptanceCriteria()
  {
    var execution = WithStagePlan();
    var run = execution.StartStepRun(null, "ExpertDeveloper", 4);
    var service = Service();
    await Assert.ThrowsAsync<DomainException>(() => service.CheckStageAsync(execution.Id, 4, run.Id, "scope-review", "Verificado", false));
    var dto = await service.CheckStageAsync(execution.Id, 4, run.Id, "acceptance-plan", "Plano e criterios vinculados", false);
    Assert.True(dto.Stages![0].Items.Single(i => i.Id == "acceptance-plan").Checked);
    Assert.DoesNotContain(dto.Items, item => item.Kind == "Step");
    await Assert.ThrowsAsync<DomainException>(() => service.CheckStageAsync(execution.Id, 4, run.Id, "diff-check", "Diff conferido", false));
  }

  [Fact]
  public async Task DiffCheckIdentifiesMissingCaAndAcceptsOnlyAfterItIsCompletedInSameAttempt()
  {
    var execution = WithStagePlan();
    var run = execution.StartStepRun(null, "ExpertDeveloper", 4);
    var service = Service();
    var error = await Assert.ThrowsAsync<DomainException>(() => service.CheckStageAsync(execution.Id, 4, run.Id,
      "diff-check", "Diff revisado sem concluir o criterio", false));
    Assert.Contains("Antes do passo 3", error.Message);
    Assert.Contains("[ac-1]", error.Message);
    Assert.Contains("Exportacao completa", error.Message);
    var before = await service.EnsureAsync(execution.Id);
    Assert.Equal("Pending", before!.Stages![0].Items.Single(i => i.Id == "diff-check").Status);
    await service.CheckAsync(execution.Id, "ac-1", "Exportacao repetida; contagem atual e diff conferidos", "agent");
    var after = await service.CheckStageAsync(execution.Id, 4, run.Id, "diff-check", "Criterio comprovado no diff atual", false);
    Assert.True(after.Stages![0].Items.Single(i => i.Id == "diff-check").Checked);
    Assert.Equal(run.Id, after.Stages[0].StepRunId);
    Assert.Single(execution.StepRuns);
  }

  [Fact]
  public async Task MongoNotApplicableStillRequiresRuntimeScopeVerification()
  {
    var execution = WithStagePlan();
    var run = execution.StartStepRun(null, "ExpertDeveloper", 4);
    await Assert.ThrowsAsync<DomainException>(() => Service().CheckStageAsync(execution.Id, 4, run.Id,
      "mongo-review", "Sem alteracao de consulta", true));
  }

  [Fact]
  public async Task RuntimeConfirmedNoDataAccessIsMarkedNotApplicableWithoutSpecialistReview()
  {
    var execution = WithStagePlan();
    execution.SetWorkspace(new("root", "repo", "repo", Issue, "artifacts", "logs"));
    var run = execution.StartStepRun(null, "ExpertDeveloper", 4);
    var review = Substitute.For<PeopleBudget.Orchestrator.Application.Interfaces.MongoReview.IMongoReviewService>();
    review.CheckAsync(execution.Id, "repo", "", Arg.Any<CancellationToken>())
      .Returns(new PeopleBudget.Orchestrator.Application.Models.MongoReview.MongoReviewGate(true, "Diff sem acesso a dados alterado."));
    var service = new ExecutionChecklistService(_checklists, _executions, _jira, mongoReview: review);
    await service.CheckAsync(execution.Id, "ac-1", "Criterio implementado e validado no diff atual", "agent");
    var result = await service.CheckStageAsync(execution.Id, 4, run.Id, "mongo-review", "Somente handler de apresentacao alterado.", false);
    var item = result.Stages!.Single(s => s.StepOrder == 4).Items.Single(i => i.Id == "mongo-review");
    Assert.True(item.Checked);
    Assert.True(item.NotApplicable);
    Assert.Contains("Diff sem acesso a dados", item.Evidence);
    await review.DidNotReceive().BeginAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<Guid?>());
  }

  [Fact]
  public async Task OnlySystemConfirmsFinalizationAfterActualCompletion()
  {
    var execution = WithStagePlan();
    var run = execution.StartStepRun(null, "ProductOwnerFinal", 9);
    var service = Service();
    await Assert.ThrowsAsync<DomainException>(() => service.CheckStageAsync(execution.Id, 9, run.Id,
      "task-finalized", "Agente diz que terminou", false));
    var before = await service.EnsureAsync(execution.Id);
    Assert.False(before!.Stages![2].Items.Single(i => i.SystemOnly).Checked);
    execution.Complete();
    var after = await service.EnsureAsync(execution.Id);
    Assert.True(after!.Stages![2].Items.Single(i => i.SystemOnly).Checked);
    Assert.False(after.Stages[2].Items.Single(i => i.Id == "business-summary").Checked);
  }

  [Fact]
  public async Task MissingChecklistForAnIssueCannotSilentlyComplete()
  {
    var execution = Running(null);
    var error = await Assert.ThrowsAsync<DomainException>(() => Service().EnsureCompleteAsync(execution.Id));
    Assert.Contains("Checklist obrigatorio indisponivel", error.Message);
  }

  [Fact]
  public async Task ComCriterios_UmItemPorCriterioEntreOsFixos()
  {
    var execution = Running("h2. ✅ Critérios de Aceite\n# Filtro visivel\n# API devolve o campo\nh2. Notas");

    var dto = await Service().EnsureAsync(execution.Id);

    Assert.NotNull(dto);
    Assert.Equal("Issue", dto.CriteriaSource);
    Assert.Equal(["branch", "ac-1", "ac-2", "pull-request", "tracker-comment"], dto.Items.Select(i => i.Id));
    Assert.Equal("Filtro visivel", dto.Items[1].Title);
    Assert.Equal(5, dto.PendingCount);
  }

  [Fact]
  public async Task SemCriterios_AguardaPassosDoAgente()
  {
    var execution = Running("h2. Descricao\nsem criterios");

    var dto = await Service().EnsureAsync(execution.Id);

    Assert.Equal("AgentSteps", dto!.CriteriaSource);
    Assert.Contains(dto.Items, i => i.Kind == "AwaitingSteps");

    var withSteps = await Service().SetStepsAsync(execution.Id, ["Endpoint", "Tela"]);
    Assert.Equal(["branch", "step-1", "step-2", "pull-request", "tracker-comment"], withSteps.Items.Select(i => i.Id));
  }

  [Fact]
  public async Task MontagemEIdempotenteEExecucaoSemIssueNaoTemChecklist()
  {
    var execution = Running("h2. Criterios de aceite\n* A");
    await Service().EnsureAsync(execution.Id);
    await Service().EnsureAsync(execution.Id);
    Assert.Equal(1, _checklists.Count);

    var semIssue = Running(null, "Atividade avulsa");
    Assert.Null(await Service().EnsureAsync(semIssue.Id));
  }

  [Fact]
  public async Task CheckEMarcacaoDoSistemaLiberamAConclusao()
  {
    var execution = Running("h2. Criterios de aceite\n* A");
    var service = Service();
    await service.EnsureAsync(execution.Id);

    var pending = await Assert.ThrowsAsync<ExecutionChecklistPendingException>(() => service.EnsureCompleteAsync(execution.Id));
    Assert.Equal(["branch", "ac-1", "pull-request", "tracker-comment"], pending.PendingItemIds);
    Assert.Contains("checklist_check", pending.Message);

    await service.MarkSystemAsync(execution.Id, EChecklistItemKind.Branch, "branch DRH-1 de origin/develop");
    await service.MarkSystemAsync(execution.Id, EChecklistItemKind.PullRequest, "PR 101");
    await service.MarkSystemAsync(execution.Id, EChecklistItemKind.TrackerComment, "comentario 9001");
    var dto = await service.CheckAsync(execution.Id, "ac-1", "teste FiltroTests verde", "agent");

    Assert.True(dto.IsComplete);
    Assert.Equal("system", dto.Items.Single(i => i.Id == "pull-request").CheckedBy);
    await service.EnsureCompleteAsync(execution.Id);
  }

  [Fact]
  public async Task CheckSemChecklist_Recusa()
  {
    var semIssue = Running(null, "Atividade avulsa");
    await Assert.ThrowsAsync<DomainException>(() => Service().CheckAsync(semIssue.Id, "ac-1", "x123", "agent"));
  }

  [Fact]
  public async Task TrackerForaNaMontagem_CriteriosChegamNaProximaLeitura()
  {
    var execution = Running(null);
    var dto = await Service().EnsureAsync(execution.Id);
    Assert.Equal("Unresolved", dto!.CriteriaSource);
    Assert.Contains(dto.Items, i => i.Id == ExecutionChecklist.AwaitingStepsItemId);
  }

  [Fact]
  public async Task Concluir_ComItemPendente_RecusaSalvoForceClose()
  {
    var execution = Running("h2. Criterios de aceite\n* A");
    var service = Service();
    await service.EnsureAsync(execution.Id);
    var handler = new TrackingLifecycleHandlers(_executions, Substitute.For<IActivityRepository>(),
      Substitute.For<IAuditLogService>(), Substitute.For<IHookEventRepository>(), Substitute.For<INotificationService>(),
      Substitute.For<ISender>(), Substitute.For<ILogger<TrackingLifecycleHandlers>>(), service);

    await Assert.ThrowsAsync<ExecutionChecklistPendingException>(
      () => handler.Handle(new CompleteExecutionCommand(execution.Id), CancellationToken.None));
    Assert.NotEqual(EExecutionStatus.Completed, execution.Status);

    var dto = await handler.Handle(new CompleteExecutionCommand(execution.Id, ForceClose: true), CancellationToken.None);
    Assert.Equal("Completed", dto.Status);
  }

  /// <summary>Repositorio em memoria com a mesma concorrencia otimista do Mongo.</summary>
  [Fact]
  public async Task AgentPlansExposeOnlyOwnedCriteriaAndTasks_AndKeepEvidenceSeparate()
  {
    var execution = Running("h2. Criterios de aceite\n* Contrato da API\n* Tela do frontend\n* Jornada compartilhada");
    var workflow = Workflow.Create("Misto", "", EWorkflowType.Simple, EWorkflowContext.Backend, Guid.NewGuid());
    workflow.AddStep(new AgentId(Guid.NewGuid()), "ExpertDeveloper", 4);
    workflow.AddStep(new AgentId(Guid.NewGuid()), "FrontendSpecialist", 5);
    execution.SnapshotPlan(workflow.Steps);
    var backend = execution.StartStepRun(null, "ExpertDeveloper", 4);
    var frontend = execution.StartStepRun(null, "FrontendSpecialist", 5);
    var service = Service();
    ExecutionWorkspaceInfo Workspace(string name) => new(name, name, name, Issue, name, name, name) { SubProjectName = name };
    await service.RegisterAgentWorkspaceAsync(execution.Id, 4, backend.Id, Workspace("backend"));
    await service.RegisterAgentWorkspaceAsync(execution.Id, 5, frontend.Id, Workspace("frontend"));
    await service.SetAgentPlanAsync(execution.Id, 4, backend.Id, [new("ac-1", ["Implementar contrato"]), new("ac-3", ["Endpoint da jornada"])], null);
    var dto = await service.SetAgentPlanAsync(execution.Id, 5, frontend.Id, [new("ac-2", ["Implementar tela"]), new("ac-3", ["Consumir endpoint"])], null);
    Assert.Equal(2, dto.StagePolicyVersion);
    Assert.DoesNotContain(dto.Stages![0].DevelopmentItems!, i => i.Id == "ac-2");
    Assert.DoesNotContain(dto.Stages[1].DevelopmentItems!, i => i.Id == "ac-1");
    Assert.Equal("backend", dto.Stages[0].RepositoryName);
    Assert.Equal("frontend", dto.Stages[1].RepositoryName);
    await service.CheckStageAsync(execution.Id, 4, backend.Id, "task-1", "Teste backend verde", false);
    dto = await service.CheckStageAsync(execution.Id, 4, backend.Id, "ac-1", "Contrato comprovado no diff", false);
    Assert.True(dto.Items.Single(i => i.Id == "ac-1").Checked);
    Assert.False(dto.Stages![1].DevelopmentItems!.Single(i => i.Id == "task-1").Checked);
    await Assert.ThrowsAsync<DomainException>(() => service.CheckAsync(execution.Id, "ac-2", "Marcacao global", "agent"));
    using var actor = Models.MongoReview.MongoReviewActorContext.Enter(new(execution.Id, null, _owner, "ExpertDeveloper"));
    await Assert.ThrowsAsync<DomainException>(() => service.SetAgentPlanAsync(execution.Id, 5, frontend.Id, [new("ac-2", ["Outra tarefa"])], null));
    await Assert.ThrowsAsync<DomainException>(() => service.CheckStageAsync(execution.Id, 5, frontend.Id, "task-1", "Outro agente", false));
  }

  private sealed class InMemoryChecklists : IExecutionChecklistRepository
  {
    private readonly Dictionary<Guid, (ExecutionChecklist Checklist, int Version)> _store = [];

    public int Count => _store.Count;

    public Task<ExecutionChecklist?> GetByExecutionAsync(Guid executionId, CancellationToken ct = default)
      => Task.FromResult(_store.TryGetValue(executionId, out var entry) ? entry.Checklist : null);

    public Task<bool> TryAddAsync(ExecutionChecklist checklist, CancellationToken ct = default)
      => Task.FromResult(_store.TryAdd(checklist.Id, (checklist, checklist.Version)));

    public Task<bool> TryReplaceAsync(ExecutionChecklist checklist, int expectedVersion, CancellationToken ct = default)
    {
      if (!_store.TryGetValue(checklist.Id, out var entry) || entry.Version != expectedVersion) return Task.FromResult(false);
      _store[checklist.Id] = (checklist, checklist.Version);
      return Task.FromResult(true);
    }
  }
}
