using PeopleBudget.Orchestrator.TestCommon;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

// Teste de INTEGRACAO do MongoWorkflowExecutionRepository. Colecao "executions".
// Status e persistido como CSUUID (statusId) via serializer custom.
[Collection("mongo")]
public class MongoWorkflowExecutionRepositoryTests
{
  [Fact]
  public async Task LocalExecutionCanOnlyBeClaimedByItsTargetMachineAndKeepsAffinityAfterApproval()
  {
    var execution = WorkflowExecution.Enqueue(WorkflowId.CreateNew(), "S1", "DRH-919", "", new(),
      ownerUserId: Guid.NewGuid().ToString(), targetMachineName: "host-a");
    await _repository.AddAsync(execution);
    Assert.Equal(EExecutionDriver.LocalWorker, execution.Driver);
    Assert.True(execution.IsQueued);
    var legacyFilter = Builders<WorkflowExecution>.Filter.Eq(e => e.Driver, EExecutionDriver.Worker)
      & Builders<WorkflowExecution>.Filter.Eq(e => e.Status, EExecutionStatus.Pending)
      & Builders<WorkflowExecution>.Filter.Eq(e => e.ClaimedBy, null);
    Assert.Equal(0, await _executions.CountDocumentsAsync(legacyFilter));
    Assert.Null(await _repository.TryClaimNextQueuedAsync("host-b/2", DateTime.UtcNow, machineName: "host-b"));
    var claimed = await _repository.TryClaimNextQueuedAsync("host-a/1", DateTime.UtcNow, machineName: "host-a");
    Assert.NotNull(claimed);
    Assert.Equal("HOST-A", claimed.TargetMachineName);
    claimed.RequeueForWorker("host-b");
    await _repository.UpdateAsync(claimed);
    Assert.Equal(EExecutionDriver.LocalWorker, claimed.Driver);
    Assert.Null(await _repository.TryClaimNextQueuedAsync("host-b/2", DateTime.UtcNow, machineName: "host-b"));
    Assert.NotNull(await _repository.TryClaimNextQueuedAsync("host-a/1", DateTime.UtcNow, machineName: "host-a"));
  }

  [Fact]
  public async Task LocalExecutionCannotBeClaimedByAnotherProcessAccountOnTheSameHost()
  {
    var execution = WorkflowExecution.Enqueue(WorkflowId.CreateNew(), "S1", "DRH-919", "", new(), targetMachineName: "host-a");
    await _repository.AddAsync(execution);
    await _executions.UpdateOneAsync(e => e.Id == execution.Id,
      Builders<WorkflowExecution>.Update.Set(e => e.TargetProcessUser, "OUTRO\\USUARIO"));
    Assert.Null(await _repository.TryClaimNextQueuedAsync("host-a/1", DateTime.UtcNow, machineName: "host-a"));
  }

  [Fact]
  public async Task LegacyExecutionBecomesLocalWhenRequeuedByTheUpdatedPortal()
  {
    var execution = WorkflowExecution.Enqueue(WorkflowId.CreateNew(), "S1", "DRH-919", "", new());
    Assert.Equal(EExecutionDriver.Worker, execution.Driver);
    execution.RequeueForWorker("host-a");
    await _repository.AddAsync(execution);
    Assert.Equal(EExecutionDriver.LocalWorker, execution.Driver);
    Assert.Null(await _repository.TryClaimNextQueuedAsync("host-b/2", DateTime.UtcNow, machineName: "host-b"));
    Assert.NotNull(await _repository.TryClaimNextQueuedAsync("host-a/1", DateTime.UtcNow, machineName: "host-a"));
  }

  private readonly MongoWorkflowExecutionRepository _repository;
  private readonly IMongoCollection<WorkflowExecution> _executions;

  [Fact]
  public async Task LatestPerActivity_GroupsBeforeCountingAndPaging_WithoutChangingHistoryOrProjectScope()
  {
    var project = Guid.NewGuid();
    var activity = Guid.NewGuid();
    var start = new DateTime(2026, 11, 19, 10, 0, 0, DateTimeKind.Utc);
    var runs = new List<WorkflowExecution>();
    for (var i = 0; i < 4; i++)
    {
      var run = WorkflowExecution.RegisterTracking(WorkflowId.CreateNew(), activity, "DRHOPERACAO-49", "Harness",
        start.AddMinutes(i), projectId: project);
      await _repository.AddAsync(run);
      runs.Add(run);
    }
    var other = WorkflowExecution.RegisterTracking(WorkflowId.CreateNew(), Guid.NewGuid(), "DRHOPERACAO-50", "Harness",
      start.AddMinutes(-1), projectId: project);
    await _repository.AddAsync(other);
    await _repository.AddAsync(WorkflowExecution.RegisterTracking(WorkflowId.CreateNew(), activity, "DRHOPERACAO-49", "Harness",
      start.AddMinutes(10), projectId: Guid.NewGuid()));

    var (first, total) = await _repository.ListAsync(null, null, null, null, null, 1, 1,
      allowedProjectIds: [project], latestPerActivity: true);
    var (second, secondTotal) = await _repository.ListAsync(null, null, null, null, null, 2, 1,
      allowedProjectIds: [project], latestPerActivity: true);
    var (empty, lastTotal) = await _repository.ListAsync(null, null, null, null, null, 3, 1,
      allowedProjectIds: [project], latestPerActivity: true);

    Assert.Equal(2, total);
    Assert.Equal(2, secondTotal);
    Assert.Equal(2, lastTotal);
    Assert.Equal(runs[3].Id, Assert.Single(first).Id);
    Assert.Equal(other.Id, Assert.Single(second).Id);
    Assert.Empty(empty);
    var (history, historyTotal) = await _repository.ListAsync(null, null, null, null, null, 1, 20,
      allowedProjectIds: [project]);
    Assert.Equal(5, historyTotal);
    Assert.Equal(5, history.Count);

    var (withinPeriod, _) = await _repository.ListAsync(null, null, null, start, start.AddMinutes(2), 1, 20,
      allowedProjectIds: [project], latestPerActivity: true);
    Assert.Equal(runs[2].Id, Assert.Single(withinPeriod).Id);
    var (outsidePeriod, zero) = await _repository.ListAsync(null, null, null, start.AddHours(1), null, 1, 20,
      allowedProjectIds: [project], latestPerActivity: true);
    Assert.Empty(outsidePeriod);
    Assert.Equal(0, zero);
  }

  [Fact]
  public async Task LatestPerActivity_PreservesSeparateLegacyExecutionsWithoutActivityId()
  {
    await _repository.AddAsync(NewExecution());
    await _repository.AddAsync(NewExecution());
    await _executions.UpdateManyAsync(Builders<WorkflowExecution>.Filter.Empty,
      Builders<WorkflowExecution>.Update.Unset(x => x.ActivityId));

    var (items, total) = await _repository.ListAsync(null, null, null, null, null, 1, 20, latestPerActivity: true);

    Assert.Equal(2, total);
    Assert.Equal(2, items.Count);
    Assert.All(items, item => Assert.Null(item.ActivityId));
  }

  public MongoWorkflowExecutionRepositoryTests(MongoFixture fixture)
  {
    _executions = fixture.Reset<WorkflowExecution>("executions");
    _repository = new MongoWorkflowExecutionRepository(fixture.Database, new NoOpDomainEventDispatcher());
  }

  private static WorkflowExecution NewExecution(
    string activityName = "DRH-1 - Titulo",
    string workflowName = "sdd-simple",
    Guid? activityId = null,
    DateTime? startedAt = null,
    string? ownerUserId = null,
    Guid? projectId = null,
    string? projectName = null)
    => WorkflowExecution.RegisterTracking(
      WorkflowId.CreateNew(),
      activityId ?? Guid.NewGuid(),
      activityName,
      workflowName,
      startedAt,
      ownerUserId,
      null,
      projectId,
      projectName);

  /// <summary>Execucao como o Portal a cria para o worker: enfileirada, driver Worker e sem
  /// dono — o unico estado em que o claim do worker acontece de verdade.</summary>
  private static WorkflowExecution NewQueuedExecution()
    => WorkflowExecution.Enqueue(
      WorkflowId.CreateNew(),
      string.Empty,
      "DRH-1 - Titulo",
      "contexto",
      [],
      activityId: Guid.NewGuid(),
      workflowName: "sdd-simple");

  [Fact]
  public async Task AddAsync_ThenGetById_RoundTrips()
  {
    var project = Guid.NewGuid();
    var execution = NewExecution(projectId: project, projectName: "HR-PEOPLEBUDGET");

    await _repository.AddAsync(execution);
    var found = await _repository.GetByIdAsync(execution.Id);

    Assert.NotNull(found);
    Assert.Equal(execution.Id, found!.Id);
    Assert.Equal("sdd-simple", found.WorkflowName);
    Assert.Equal("DRH-1 - Titulo", found.ActivityName);
    Assert.Equal(EExecutionStatus.Pending, found.Status);
    Assert.Equal(project, found.ProjectId);
    Assert.Equal("HR-PEOPLEBUDGET", found.ProjectName);
  }

  [Fact]
  public async Task GetByIdAsync_WhenMissing_ReturnsNull()
  {
    Assert.Null(await _repository.GetByIdAsync(Guid.NewGuid()));
  }

  [Fact]
  public async Task UpdateAsync_PersistsStatusTransition()
  {
    var execution = NewExecution();
    await _repository.AddAsync(execution);

    execution.Complete();
    await _repository.UpdateAsync(execution);

    var found = await _repository.GetByIdAsync(execution.Id);
    Assert.Equal(EExecutionStatus.Completed, found!.Status);
    Assert.NotNull(found.CompletedAt);
  }

  [Fact]
  public async Task ListAsync_FiltersByStatus()
  {
    var completed = NewExecution();
    completed.Complete();
    await _repository.AddAsync(completed);
    await _repository.AddAsync(NewExecution());

    var (items, total) = await _repository.ListAsync(
      status: EExecutionStatus.Completed, workflow: null, issue: null, from: null, to: null,
      page: 1, pageSize: 20);

    Assert.Equal(1, total);
    Assert.Equal(completed.Id, items[0].Id);
  }

  [Fact]
  public async Task ListAsync_FiltersByWorkflowName()
  {
    await _repository.AddAsync(NewExecution(workflowName: "basic"));
    await _repository.AddAsync(NewExecution(workflowName: "sdd-simple"));

    var (items, total) = await _repository.ListAsync(
      status: null, workflow: "basic", issue: null, from: null, to: null, page: 1, pageSize: 20);

    Assert.Equal(1, total);
    Assert.Equal("basic", items[0].WorkflowName);
  }

  [Fact]
  public async Task ListAsync_FiltersByActivityId()
  {
    var activityId = Guid.NewGuid();
    await _repository.AddAsync(NewExecution(activityId: activityId));
    await _repository.AddAsync(NewExecution());

    var (items, total) = await _repository.ListAsync(
      status: null, workflow: null, issue: null, from: null, to: null, page: 1, pageSize: 20,
      activityId: activityId);

    Assert.Equal(1, total);
    Assert.Equal(activityId, items[0].ActivityId);
  }

  [Fact]
  public async Task ListAsync_FiltersByIssue_LegacyFallback()
  {
    await _repository.AddAsync(NewExecution(activityName: "DRH-99 - Alvo"));
    await _repository.AddAsync(NewExecution(activityName: "DRH-11 - Outro"));

    var (items, total) = await _repository.ListAsync(
      status: null, workflow: null, issue: "DRH-99", from: null, to: null, page: 1, pageSize: 20);

    Assert.Equal(1, total);
    Assert.Equal("DRH-99", items[0].Issue);
  }

  [Fact]
  public async Task ListAsync_FiltersByOwner()
  {
    await _repository.AddAsync(NewExecution(ownerUserId: "owner-1"));
    await _repository.AddAsync(NewExecution(ownerUserId: "owner-2"));

    var (_, total) = await _repository.ListAsync(
      status: null, workflow: null, issue: null, from: null, to: null, page: 1, pageSize: 20,
      ownerUserId: "owner-1");

    Assert.Equal(1, total);
  }

  [Fact]
  public async Task ListAsync_FiltersByDateRangeAndClampsPagination()
  {
    var inRange = NewExecution(startedAt: new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc));
    await _repository.AddAsync(inRange);
    var outOfRange = NewExecution(startedAt: new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    await _repository.AddAsync(outOfRange);

    var (items, total) = await _repository.ListAsync(
      status: null, workflow: null, issue: null,
      from: new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
      to: new DateTime(2025, 12, 31, 0, 0, 0, DateTimeKind.Utc),
      page: 0, pageSize: 500);

    Assert.Equal(1, total);
    Assert.Equal(inRange.Id, items[0].Id);
  }

  [Fact]
  public async Task GetForMetricsAsync_ReturnsInRangeAndFiltersByOwner()
  {
    var from = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    var to = new DateTime(2025, 12, 31, 0, 0, 0, DateTimeKind.Utc);

    await _repository.AddAsync(NewExecution(startedAt: new DateTime(2025, 3, 1, 0, 0, 0, DateTimeKind.Utc), ownerUserId: "owner-1"));
    await _repository.AddAsync(NewExecution(startedAt: new DateTime(2025, 4, 1, 0, 0, 0, DateTimeKind.Utc), ownerUserId: "owner-2"));
    await _repository.AddAsync(NewExecution(startedAt: new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), ownerUserId: "owner-1"));

    var all = await _repository.GetForMetricsAsync(from, to);
    Assert.Equal(2, all.Count);

    var scoped = await _repository.GetForMetricsAsync(from, to, ownerUserId: "owner-1");
    Assert.Single(scoped);
  }

  /// <summary>Recorte por projeto do Painel Workflow: so o projeto pedido; lista vazia nao
  /// ve nada; null nao restringe.</summary>
  [Fact]
  public async Task GetForMetricsAsync_FiltersByAllowedProjects()
  {
    var from = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    var to = new DateTime(2025, 12, 31, 0, 0, 0, DateTimeKind.Utc);
    var active = Guid.NewGuid();
    var other = Guid.NewGuid();
    var startedAt = new DateTime(2025, 3, 1, 0, 0, 0, DateTimeKind.Utc);

    await _repository.AddAsync(NewExecution(startedAt: startedAt, ownerUserId: "owner-1", projectId: active));
    await _repository.AddAsync(NewExecution(startedAt: startedAt, ownerUserId: "owner-2", projectId: active));
    await _repository.AddAsync(NewExecution(startedAt: startedAt, ownerUserId: "owner-1", projectId: other));

    var inProject = await _repository.GetForMetricsAsync(from, to, allowedProjectIds: new[] { active });
    Assert.Equal(2, inProject.Count);
    Assert.All(inProject, e => Assert.Equal(active, e.ProjectId));

    Assert.Empty(await _repository.GetForMetricsAsync(from, to, allowedProjectIds: Array.Empty<Guid>()));
    Assert.Equal(3, (await _repository.GetForMetricsAsync(from, to)).Count);
  }

  /// <summary>
  /// Gravar NAO ressuscita execucao cancelada (RIC-227, Frente 6).
  ///
  /// <para>Quem executa carrega o aggregate em memoria e o regrava inteiro a cada passo. Se
  /// alguem cancela nesse meio tempo, a gravacao seguinte devolvia o status antigo por cima:
  /// medido em 04/08, o cancelamento foi aceito pela API e segundos depois o documento estava
  /// "Em andamento" de novo, com o motivo apagado. Vigiar por heartbeat nao basta — a
  /// verificacao roda a cada 30s e perde a corrida.</para>
  /// </summary>
  [Fact]
  public async Task UpdateAsync_AfterCancellation_DoesNotBringTheExecutionBack()
  {
    var execution = NewQueuedExecution();
    await _repository.AddAsync(execution);

    var cancelledByOperator = await _repository.GetByIdAsync(execution.Id);
    cancelledByOperator!.CancelRequested("cancelada no Portal");
    await _repository.UpdateAsync(cancelledByOperator);

    execution.TryClaim("worker-que-nao-viu", DateTime.UtcNow);
    await _repository.UpdateAsync(execution);

    var stored = await _repository.GetByIdAsync(execution.Id);
    Assert.Equal(EExecutionStatus.Cancelled, stored!.Status);
    Assert.Equal("cancelada no Portal", stored.FailureReason);
  }

  /// <summary>Execucao que NAO foi cancelada continua sendo gravada normalmente — a condicao
  /// nao pode travar o caminho comum.</summary>
  [Fact]
  public async Task UpdateAsync_WithoutCancellation_PersistsAsUsual()
  {
    var execution = NewQueuedExecution();
    await _repository.AddAsync(execution);

    Assert.True(execution.TryClaim("worker-1", DateTime.UtcNow));
    await _repository.UpdateAsync(execution);

    var stored = await _repository.GetByIdAsync(execution.Id);
    Assert.Equal("worker-1", stored!.ClaimedBy);
  }

  /// <summary>O proprio cancelamento precisa poder ser gravado.</summary>
  [Fact]
  public async Task UpdateAsync_TheCancellationItself_IsPersisted()
  {
    var execution = NewExecution();
    await _repository.AddAsync(execution);

    execution.CancelRequested("parar agora");
    await _repository.UpdateAsync(execution);

    var stored = await _repository.GetByIdAsync(execution.Id);
    Assert.Equal(EExecutionStatus.Cancelled, stored!.Status);
  }

  /// <summary>Execucao ausente manda parar — e o sinal que contem CLI orfa quando o registro
  /// some da colecao (RIC-227, Frente 12).</summary>
  [Fact]
  public async Task IsCancellationRequestedAsync_WhenExecutionIsGone_ReturnsTrue()
    => Assert.True(await _repository.IsCancellationRequestedAsync(Guid.NewGuid()));

  /// <summary>
  /// Os passos pendentes de aprovacao tem que VOLTAR da leitura (RIC-227, Frente 19).
  ///
  /// <para>Gravar nao basta: a retomada roda em outro processo e le o documento de novo. Se a
  /// colecao nao desserializa, o worker acha que nao ha ramo pendente e cai no calculo por
  /// ordem — que e exatamente o comportamento que a Frente 18 veio corrigir.</para>
  /// </summary>
  [Fact]
  public async Task AwaitingStepOrders_SurviveTheRoundTrip()
  {
    var execution = NewExecution();
    await _repository.AddAsync(execution);

    execution.AwaitApproval("gate do backend", 4);
    execution.AwaitApproval("gate do frontend", 5);
    await _repository.UpdateAsync(execution);

    var stored = await _repository.GetByIdAsync(execution.Id);

    Assert.Equal(new[] { 4, 5 }, stored!.AwaitingStepOrders.Order());
  }

  /// <summary>
  /// Reproduz a sequencia REAL do fan-out, cada etapa relendo do banco como os processos de
  /// verdade fazem (RIC-227, Frente 19).
  ///
  /// <para>Medido na DRHOPERACAO-53 em 05/08: o documento tinha <c>[5,4]</c> depois da parada
  /// e chegou VAZIO na retomada, que caiu no calculo por ordem. O round-trip simples passa,
  /// entao o defeito — se existir — esta na sequencia: parar nos dois ramos, aprovar num
  /// processo (API) e retomar em outro (worker).</para>
  /// </summary>
  [Fact]
  public async Task FanOut_ApproveInOneProcess_ResumeInAnother_KeepsTheBranches()
  {
    var queued = NewQueuedExecution();
    await _repository.AddAsync(queued);

    var driving = await _repository.GetByIdAsync(queued.Id);
    driving!.AwaitApproval("gate do frontend", 5);
    driving.AwaitApproval("gate do backend", 4);
    await _repository.UpdateAsync(driving);

    var portal = await _repository.GetByIdAsync(queued.Id);
    portal!.Approve("pode implementar");
    portal.RequeueForWorker();
    await _repository.UpdateAsync(portal);

    var worker = await _repository.GetByIdAsync(queued.Id);

    Assert.Equal(new[] { 4, 5 }, worker!.AwaitingStepOrders.Order());
    Assert.Equal(4, worker.ConsumeAwaitingStepOrder());
  }

  /// <summary>
  /// O worker NAO carrega por GetById: ele carrega pelo CLAIM (RIC-227).
  ///
  /// <para>Aprovar um gate devolve a execucao para a fila, e quem a pega de volta e
  /// <see cref="MongoWorkflowExecutionRepository.TryClaimNextQueuedAsync"/> — um
  /// <c>FindOneAndUpdate</c> que devolve o documento ja alterado. E o unico caminho de leitura
  /// do fluxo real que os demais testes nao exercitavam.</para>
  ///
  /// <para>Medido na DRHOPERACAO-53 em 05/08: o documento tinha <c>[5,4]</c> depois da parada e
  /// a retomada entrou por "proximo por ordem", como se nao houvesse ramo pendente.</para>
  /// </summary>
  [Fact]
  public async Task FanOut_WhatTheWorkerClaims_StillCarriesTheBranches()
  {
    var queued = NewQueuedExecution();
    await _repository.AddAsync(queued);

    var driving = await _repository.GetByIdAsync(queued.Id);
    driving!.AwaitApproval("gate do frontend", 5);
    driving.AwaitApproval("gate do backend", 4);
    await _repository.UpdateAsync(driving);

    var portal = await _repository.GetByIdAsync(queued.Id);
    portal!.Approve("pode implementar");
    portal.RequeueForWorker();
    await _repository.UpdateAsync(portal);

    var claimed = await _repository.TryClaimNextQueuedAsync("worker-1", DateTime.UtcNow);

    Assert.NotNull(claimed);
    Assert.Equal(new[] { 4, 5 }, claimed!.AwaitingStepOrders.Order());
  }
}
