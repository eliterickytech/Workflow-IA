using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Events;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Workflow;

public class WorkflowExecutionTests
{
  // Execucao ja Running (via Start curto). ActivityName = "DRH-1 - Titulo".
  private static WorkflowExecution NewRunning()
    => WorkflowExecution.Start(
      WorkflowId.CreateNew(), "sprint-1", "DRH-1 - Titulo", new List<string> { "ui" });

  // Execucao tracking-only, comeca em Pending.
  private static WorkflowExecution NewTracking()
    => WorkflowExecution.RegisterTracking(
      WorkflowId.CreateNew(), Guid.NewGuid(), "DRH-2 - X", "Basic");

  // ---------- Start ----------

  [Fact]
  public void Start_Full_SetsRunningWithAllFieldsAndRaisesEvent()
  {
    var wfId = WorkflowId.CreateNew();
    var actId = Guid.NewGuid();
    var projId = Guid.NewGuid();

    var sut = WorkflowExecution.Start(
      wfId, "s1", "DRH-1 - Titulo", "ctx",
      new List<string> { "ui", "worker" },
      "user-1", "u@x.com", actId, projId, "HR-PEOPLEBUDGET");

    Assert.Equal(wfId, sut.WorkflowId);
    Assert.Equal(EExecutionStatus.Running, sut.Status);
    Assert.Equal("s1", sut.Sprint);
    Assert.Equal("DRH-1 - Titulo", sut.Activity);
    Assert.Equal("ctx", sut.Context);
    Assert.Equal("user-1", sut.OwnerUserId);
    Assert.Equal("u@x.com", sut.OwnerEmail);
    Assert.Equal(actId, sut.ActivityId);
    Assert.Equal("DRH-1 - Titulo", sut.ActivityName);
    Assert.Equal(projId, sut.ProjectId);
    Assert.Equal("HR-PEOPLEBUDGET", sut.ProjectName);
    Assert.Equal(2, sut.Projects.Count);
    Assert.NotEqual(Guid.Empty, sut.Id);
    Assert.Contains(sut.DomainEvents, e => e is WorkflowStartedEvent);
  }

  [Fact]
  public void Start_Short_DefaultsContextToEmpty()
  {
    var sut = WorkflowExecution.Start(
      WorkflowId.CreateNew(), "s", "act", new List<string>());

    Assert.Equal(string.Empty, sut.Context);
    Assert.Equal(EExecutionStatus.Running, sut.Status);
    Assert.Empty(sut.Projects);
  }

  [Fact]
  public void Issue_DerivesCodePartFromActivityName()
  {
    var sut = NewRunning();

    Assert.Equal("DRH-1", sut.Issue);
  }

  [Fact]
  public void StatusIdAndStatusName_DeriveFromStatus()
  {
    var sut = NewRunning();

    Assert.Equal(ExecutionStatusCatalog.RunningId, sut.StatusId);
    Assert.Equal("Em andamento", sut.StatusName);
  }

  // ---------- RegisterTracking ----------

  [Fact]
  public void RegisterTracking_SetsPendingWithFieldsAndRaisesEvent()
  {
    var wfId = WorkflowId.CreateNew();
    var actId = Guid.NewGuid();
    var projId = Guid.NewGuid();
    var started = new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    var sut = WorkflowExecution.RegisterTracking(
      wfId, actId, "DRH-2 - X", "Basic", started, "u1", "e@x.com", projId, "HR");

    Assert.Equal(EExecutionStatus.Pending, sut.Status);
    Assert.Equal(wfId, sut.WorkflowId);
    Assert.Equal(actId, sut.ActivityId);
    Assert.Equal("DRH-2 - X", sut.ActivityName);
    Assert.Equal("Basic", sut.WorkflowName);
    Assert.Equal(started, sut.StartedAt);
    Assert.Equal(projId, sut.ProjectId);
    Assert.Equal("HR", sut.ProjectName);
    Assert.Contains(sut.DomainEvents, e => e is WorkflowStartedEvent);
  }

  [Fact]
  public void RegisterTracking_WithoutStartedAt_UsesUtcNow()
  {
    var before = DateTime.UtcNow.AddSeconds(-1);

    var sut = WorkflowExecution.RegisterTracking(
      WorkflowId.CreateNew(), Guid.NewGuid(), "n", "w");

    Assert.InRange(sut.StartedAt, before, DateTime.UtcNow.AddSeconds(1));
  }

  // ---------- SetProject ----------

  [Fact]
  public void SetProject_SetsIdAndTrimsName()
  {
    var sut = NewRunning();
    var id = Guid.NewGuid();

    sut.SetProject(id, "  HR-PEOPLEBUDGET  ");

    Assert.Equal(id, sut.ProjectId);
    Assert.Equal("HR-PEOPLEBUDGET", sut.ProjectName);
  }

  [Fact]
  public void SetProject_WhitespaceName_SetsNull()
  {
    var sut = NewRunning();

    sut.SetProject(null, "   ");

    Assert.Null(sut.ProjectId);
    Assert.Null(sut.ProjectName);
  }

  // ---------- SnapshotPlan ----------

  /// <summary>A ordem do cadastro entra no plano como esta. Havia um encoding "x10" aqui
  /// (35 no cadastro queria dizer 3.5) que colocava a etapa depois da de numero 5; hoje
  /// ordem de step e inteira e consecutiva, e o snapshot apenas copia.</summary>
  [Fact]
  public void SnapshotPlan_PopulatesFromStepsPreservingIntegerOrder()
  {
    var workflow = WorkflowAggregate.Create("W", "d", default, default, Guid.NewGuid());
    workflow.AddStep(AgentId.CreateNew(), "PO", 1);
    workflow.AddStep(AgentId.CreateNew(), "Reviewer", 2, requiresApproval: true);
    workflow.AddStep(AgentId.CreateNew(), "Arch", 3);
    var sut = NewRunning();

    sut.SnapshotPlan(workflow.Steps);

    Assert.Equal(3, sut.PlannedSteps.Count);
    var ordered = sut.PlannedSteps.OrderBy(p => p.Order).ToList();
    Assert.Equal(1, ordered[0].Order);
    Assert.Equal("PO", ordered[0].AgentName);
    Assert.False(ordered[0].RequiresApproval);
    Assert.Equal("Normal", ordered[0].StepType);
    Assert.Equal(2, ordered[1].Order);
    Assert.True(ordered[1].RequiresApproval);
    Assert.Equal(3, ordered[2].Order);
  }

  [Fact]
  public void SnapshotPlan_NullSteps_IsNoOp()
  {
    var sut = NewRunning();

    sut.SnapshotPlan(null!);

    Assert.Empty(sut.PlannedSteps);
  }

  [Fact]
  public void SnapshotPlan_WhenAlreadyPlanned_IsIdempotent()
  {
    var first = WorkflowAggregate.Create("W", "d", default, default, Guid.NewGuid());
    first.AddStep(AgentId.CreateNew(), "PO", 1);
    first.AddStep(AgentId.CreateNew(), "Dev", 2);
    var second = WorkflowAggregate.Create("W2", "d", default, default, Guid.NewGuid());
    second.AddStep(AgentId.CreateNew(), "QA", 1);
    var sut = NewRunning();

    sut.SnapshotPlan(first.Steps);
    sut.SnapshotPlan(second.Steps);

    Assert.Equal(2, sut.PlannedSteps.Count);
  }

  // ---------- StartStepRun ----------

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void StartStepRun_EmptyAgentName_Throws(string agentName)
  {
    var sut = NewRunning();

    Assert.Throws<ArgumentException>(() => sut.StartStepRun(null, agentName, 1));
  }

  [Fact]
  public void StartStepRun_FromPending_TransitionsToRunning()
  {
    var sut = NewTracking();

    var run = sut.StartStepRun(Guid.NewGuid(), "PO", 1);

    Assert.Equal(EExecutionStatus.Running, sut.Status);
    Assert.Single(sut.StepRuns);
    Assert.Equal("PO", run.AgentName);
    Assert.Equal(1, run.StepOrder);
    Assert.Equal(0, run.Retries);
    Assert.Null(run.EndedAt);
  }

  [Fact]
  public void StartStepRun_WhenAlreadyRunning_StaysRunning()
  {
    var sut = NewRunning();

    sut.StartStepRun(Guid.NewGuid(), "PO", 1);

    Assert.Equal(EExecutionStatus.Running, sut.Status);
  }

  [Fact]
  public void StartStepRun_DuplicateOpenRun_ReturnsExisting()
  {
    var sut = NewRunning();
    var agentId = Guid.NewGuid();

    var run1 = sut.StartStepRun(agentId, "PO", 1);
    var run2 = sut.StartStepRun(agentId, "PO", 1);

    Assert.Same(run1, run2);
    Assert.Single(sut.StepRuns);
  }

  [Theory]
  [InlineData("cli", "Cli")]
  [InlineData("CLI", "Cli")]
  [InlineData("maf", "Maf")]
  [InlineData("Chat", "Chat")]
  [InlineData("weird", null)]
  [InlineData("   ", null)]
  [InlineData(null, null)]
  public void StartStepRun_NormalizesExecutionMode(string? raw, string? expected)
  {
    var sut = NewTracking();

    var run = sut.StartStepRun(Guid.NewGuid(), "PO", 1, executionMode: raw);

    Assert.Equal(expected, run.ExecutionMode);
  }

  [Fact]
  public void StartStepRun_SetsSubProjectTrimmed()
  {
    var sut = NewRunning();
    var spId = Guid.NewGuid();
    var startedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    var run = sut.StartStepRun(null, "Dev", 2, startedAt, spId, "  Worker  ");

    Assert.Equal(spId, run.SubProjectId);
    Assert.Equal("Worker", run.SubProjectName);
    Assert.Equal(startedAt, run.StartedAt);
  }

  [Fact]
  public void StartStepRun_WhitespaceSubProjectName_SetsNull()
  {
    var sut = NewRunning();

    var run = sut.StartStepRun(null, "Dev", 2, subProjectName: "   ");

    Assert.Null(run.SubProjectName);
  }

  // ---------- EndStepRun ----------

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void EndStepRun_EmptyAgentName_Throws(string agentName)
  {
    var sut = NewRunning();

    Assert.Throws<ArgumentException>(() => sut.EndStepRun(null, agentName, 1));
  }

  [Fact]
  public void EndStepRun_ClosesMatchingOpenRunAndComputesDuration()
  {
    var sut = NewRunning();
    var agentId = Guid.NewGuid();
    var t0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    var start = sut.StartStepRun(agentId, "PO", 1, t0);

    var end = sut.EndStepRun(agentId, "PO", 1, t0.AddSeconds(30), outputSummary: "done");

    Assert.Same(start, end);
    Assert.Equal(t0.AddSeconds(30), end.EndedAt);
    Assert.Equal(30, end.DurationSeconds);
    Assert.Equal("done", end.OutputSummary);
  }

  [Fact]
  public void EndStepRun_NoMatch_CreatesTerminatedRun()
  {
    var sut = NewRunning();

    var end = sut.EndStepRun(Guid.NewGuid(), "PO", 1);

    Assert.Single(sut.StepRuns);
    Assert.NotNull(end.EndedAt);
    Assert.Equal(0, end.Retries);
    Assert.Equal(0, sut.TotalTokens);
    Assert.Equal(0m, sut.TotalCostUsd);
  }

  [Fact]
  public void EndStepRun_ExplicitDurationSeconds_UsedAsIs()
  {
    var sut = NewRunning();

    var end = sut.EndStepRun(null, "PO", 1, durationSeconds: 120);

    Assert.Equal(120, end.DurationSeconds);
  }

  [Fact]
  public void EndStepRun_WithTokensAndCost_AccumulatesTotals()
  {
    var sut = NewRunning();
    sut.StartStepRun(Guid.NewGuid(), "PO", 1);

    var end = sut.EndStepRun(null, "PO", 1, tokensUsed: 100, costUsd: 0.5m);

    Assert.Equal(100, sut.TotalTokens);
    Assert.Equal(0.5m, sut.TotalCostUsd);
    Assert.Equal(100, end.TokensUsed);
    Assert.Equal(0.5m, end.CostUsd);
  }

  // ---------- AttributeStepRunUsage (RIC-257) ----------

  /// <summary>
  /// O defeito que motivou o metodo: a execucao somava 54 milhoes de tokens e US$ 40,
  /// e toda etapa gravava zero. Sem isto nao ha como dizer QUAL etapa gastou.
  /// </summary>
  [Fact]
  public void AttributeStepRunUsage_GravaConsumoNaEtapa()
  {
    var sut = NewRunning();
    sut.StartStepRun(Guid.NewGuid(), "ExpertDeveloper", 5);

    var run = sut.AttributeStepRunUsage(
      "ExpertDeveloper", 5, turnIndex: null, tokensUsed: 41_000_000, costUsd: 28.10m,
      turns: 87, apiDurationMs: 2_231_000);

    Assert.NotNull(run);
    Assert.Equal(41_000_000, run!.TokensUsed);
    Assert.Equal(28.10m, run.CostUsd);
    Assert.Equal(87, run.Turns);
    Assert.Equal(2_231_000, run.ApiDurationMs);
  }

  /// <summary>
  /// Custo zero de CLI que nao informa dolar e desconhecido, nao gratis (RIC-271): a etapa
  /// guarda a origem para a UI mostrar "nao reportado" em vez de US$ 0,0000.
  /// </summary>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void AttributeStepRunUsage_GuardaSeOCustoFoiReportado(bool reported)
  {
    var sut = NewRunning();
    sut.StartStepRun(Guid.NewGuid(), "ExpertDeveloper", 5);

    var run = sut.AttributeStepRunUsage(
      "ExpertDeveloper", 5, turnIndex: null, tokensUsed: 10, costUsd: reported ? 0.2m : 0m, costReported: reported);

    Assert.Equal(reported, run!.CostReported);
  }

  [Fact]
  public void AttributeStepRunUsage_SemInformarOrigem_DeixaCostReportedNulo()
  {
    var sut = NewRunning();
    sut.StartStepRun(Guid.NewGuid(), "ExpertDeveloper", 5);

    Assert.Null(sut.AttributeStepRunUsage("ExpertDeveloper", 5, null, 10, 0.2m)!.CostReported);
  }

  /// <summary>
  /// A armadilha do conserto: <c>AddStepResult</c> ja soma os totais. Se a atribuicao por
  /// etapa somasse tambem, o relatorio passaria a acusar o dobro do gasto real — trocar um
  /// numero ausente por um numero errado seria pior do que o defeito original.
  /// </summary>
  [Fact]
  public void AttributeStepRunUsage_NaoSomaNosTotais()
  {
    var sut = NewRunning();
    sut.StartStepRun(Guid.NewGuid(), "ExpertDeveloper", 5);
    sut.AddStepResult(AgentId.CreateNew(), "ExpertDeveloper", 5, 41_000_000, 28.10m, "saida");

    sut.AttributeStepRunUsage(
      "ExpertDeveloper", 5, turnIndex: null, tokensUsed: 41_000_000, costUsd: 28.10m);

    Assert.Equal(41_000_000, sut.TotalTokens);
    Assert.Equal(28.10m, sut.TotalCostUsd);
  }

  /// <summary>Fechar a etapa depois de atribuir preserva o consumo: o fechamento nao passa
  /// tokens neste caminho, e ausencia nao pode virar zero.</summary>
  [Fact]
  public void AttributeStepRunUsage_SeguidoDeEndStepRun_PreservaConsumo()
  {
    var sut = NewRunning();
    sut.StartStepRun(Guid.NewGuid(), "ExpertDeveloper", 5);
    sut.AddStepResult(AgentId.CreateNew(), "ExpertDeveloper", 5, 41_000_000, 28.10m, "saida");
    sut.AttributeStepRunUsage(
      "ExpertDeveloper", 5, turnIndex: null, tokensUsed: 41_000_000, costUsd: 28.10m, turns: 87);

    var end = sut.EndStepRun(null, "ExpertDeveloper", 5, outputSummary: "ok");

    Assert.Equal(41_000_000, end.TokensUsed);
    Assert.Equal(28.10m, end.CostUsd);
    Assert.Equal(87, end.Turns);
    Assert.Equal(41_000_000, sut.TotalTokens);
  }

  /// <summary>Numa mesa redonda cada turno tem registro proprio; o consumo de um turno nao
  /// pode cair no turno anterior do mesmo agente.</summary>
  [Fact]
  public void AttributeStepRunUsage_MesaRedonda_AtribuiAoTurnoCerto()
  {
    var sut = NewRunning();
    var agentId = Guid.NewGuid();
    sut.StartStepRun(agentId, "Arquiteto", 3, turnIndex: 1);
    sut.StartStepRun(agentId, "Arquiteto", 3, turnIndex: 2);

    sut.AttributeStepRunUsage("Arquiteto", 3, turnIndex: 2, tokensUsed: 500, costUsd: 0.2m);

    var turno1 = sut.StepRuns.Single(r => r.TurnIndex == 1);
    var turno2 = sut.StepRuns.Single(r => r.TurnIndex == 2);
    Assert.Equal(0, turno1.TokensUsed);
    Assert.Equal(500, turno2.TokensUsed);
  }

  /// <summary>Sem etapa aberta correspondente nao se inventa registro: um consumo sem inicio
  /// nem fim nao descreve etapa nenhuma e sujaria a timeline.</summary>
  [Fact]
  public void AttributeStepRunUsage_SemEtapaAberta_NaoCriaRegistro()
  {
    var sut = NewRunning();

    var run = sut.AttributeStepRunUsage("PO", 1, turnIndex: null, tokensUsed: 100, costUsd: 1m);

    Assert.Null(run);
    Assert.Empty(sut.StepRuns);
  }

  /// <summary>O agente externo que reporta uso pela API de tracking nao passa por
  /// <c>AddStepResult</c>; nesse caminho o fechamento continua sendo o dono do total.</summary>
  [Fact]
  public void EndStepRun_CaminhoDeTracking_ContinuaSomando()
  {
    var sut = NewRunning();
    sut.StartStepRun(Guid.NewGuid(), "AgenteExterno", 1);

    sut.EndStepRun(null, "AgenteExterno", 1, tokensUsed: 100, costUsd: 0.5m);

    Assert.Equal(100, sut.TotalTokens);
    Assert.Equal(0.5m, sut.TotalCostUsd);
  }

  // ---------- SetStepRunSubProject ----------

  [Fact]
  public void SetStepRunSubProject_Found_SetsTrimmed()
  {
    var sut = NewRunning();
    var run = sut.StartStepRun(Guid.NewGuid(), "PO", 1);
    var spId = Guid.NewGuid();

    var result = sut.SetStepRunSubProject(run.Id, spId, "  Management  ");

    Assert.Same(run, result);
    Assert.Equal(spId, run.SubProjectId);
    Assert.Equal("Management", run.SubProjectName);
  }

  [Fact]
  public void SetStepRunSubProject_NullId_Clears()
  {
    var sut = NewRunning();
    var run = sut.StartStepRun(Guid.NewGuid(), "PO", 1, subProjectId: Guid.NewGuid(), subProjectName: "Worker");

    sut.SetStepRunSubProject(run.Id, null, null);

    Assert.Null(run.SubProjectId);
    Assert.Null(run.SubProjectName);
  }

  [Fact]
  public void SetStepRunSubProject_NotFound_Throws()
  {
    var sut = NewRunning();

    Assert.Throws<InvalidOperationException>(
      () => sut.SetStepRunSubProject(Guid.NewGuid(), null, null));
  }

  // ---------- RecordStepRetry ----------

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void RecordStepRetry_EmptyAgentName_Throws(string agentName)
  {
    var sut = NewRunning();

    Assert.Throws<ArgumentException>(() => sut.RecordStepRetry(null, agentName, 1));
  }

  [Fact]
  public void RecordStepRetry_NoExisting_CreatesStubWithRetriesOne()
  {
    var sut = NewRunning();

    var run = sut.RecordStepRetry(Guid.NewGuid(), "PO", 1, "timeout");

    Assert.Single(sut.StepRuns);
    Assert.Equal(1, run.Retries);
    Assert.Equal("timeout", run.LastRetryReason);
  }

  [Fact]
  public void RecordStepRetry_Existing_IncrementsCounter()
  {
    var sut = NewRunning();
    var agentId = Guid.NewGuid();
    sut.StartStepRun(agentId, "PO", 1);

    var r1 = sut.RecordStepRetry(agentId, "PO", 1, "first");
    var r2 = sut.RecordStepRetry(agentId, "PO", 1, "second");

    Assert.Same(r1, r2);
    Assert.Equal(2, r2.Retries);
    Assert.Equal("second", r2.LastRetryReason);
    Assert.Single(sut.StepRuns);
  }

  // ---------- SetWorkspace ----------

  [Fact]
  public void SetWorkspace_StoresWorkspaceInfo()
  {
    var sut = NewRunning();
    var ws = new ExecutionWorkspaceInfo("root", "src", "repo", "branch", "art", "logs");

    sut.SetWorkspace(ws);

    Assert.Same(ws, sut.Workspace);
  }

  // ---------- AddStepResult ----------

  [Fact]
  public void AddStepResult_WhenRunning_AddsAccumulatesAndRaisesEvent()
  {
    var sut = NewRunning();
    var agentId = AgentId.CreateNew();

    sut.AddStepResult(agentId, "PO", 1, 500, 1.25m, "output");

    Assert.Single(sut.Steps);
    Assert.Equal(500, sut.TotalTokens);
    Assert.Equal(1.25m, sut.TotalCostUsd);
    var step = sut.Steps.First();
    Assert.Equal(agentId, step.AgentId);
    Assert.Equal("PO", step.AgentName);
    Assert.Equal(1, step.StepOrder);
    Assert.Equal("output", step.Output);
    Assert.Contains(sut.DomainEvents, e => e is WorkflowStepCompletedEvent);
  }

  [Fact]
  public void AddStepResult_WhenNotRunning_Throws()
  {
    var sut = NewTracking(); // Pending

    Assert.Throws<DomainException>(
      () => sut.AddStepResult(AgentId.CreateNew(), "PO", 1, 0, 0m, "x"));
  }

  // ---------- AddActionResult / AddArtifact ----------

  [Fact]
  public void AddActionResult_AppendsAction()
  {
    var sut = NewRunning();
    var t0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    sut.AddActionResult("git", "repo", "ok", "out", null, t0, t0.AddSeconds(5));

    Assert.Single(sut.Actions);
    var action = sut.Actions.First();
    Assert.Equal("git", action.ActionType);
    Assert.Equal("repo", action.Target);
    Assert.Equal("ok", action.Status);
  }

  [Fact]
  public void AddArtifact_AppendsArtifact()
  {
    var sut = NewRunning();

    sut.AddArtifact("plan.md", "data/out/x/plan.md", "markdown");

    Assert.Single(sut.Artifacts);
    var artifact = sut.Artifacts.First();
    Assert.Equal("plan.md", artifact.Name);
    Assert.Equal("markdown", artifact.ArtifactType);
  }

  // ---------- Approval flow ----------

  [Fact]
  public void AwaitApproval_SetsStatusAndFeedback()
  {
    var sut = NewRunning();

    sut.AwaitApproval("please review");

    Assert.Equal(EExecutionStatus.AwaitingApproval, sut.Status);
    Assert.Equal("please review", sut.ApprovalFeedback);
  }

  [Fact]
  public void Approve_WhenAwaiting_SetsBypassKeepsStatus()
  {
    var sut = NewRunning();
    sut.AwaitApproval();

    sut.Approve("ok");

    Assert.True(sut.ApprovalBypassed);
    Assert.Equal("ok", sut.ApprovalFeedback);
    Assert.Equal(EExecutionStatus.AwaitingApproval, sut.Status);
  }

  [Fact]
  public void Approve_WhenNotAwaiting_Throws()
  {
    var sut = NewRunning();

    Assert.Throws<DomainException>(() => sut.Approve());
  }

  [Fact]
  public void ConsumeApprovalBypass_ClearsFlag()
  {
    var sut = NewRunning();
    sut.AwaitApproval();
    sut.Approve();

    sut.ConsumeApprovalBypass();

    Assert.False(sut.ApprovalBypassed);
  }

  // ---------- Reject / Resume ----------

  [Fact]
  public void Reject_SetsRejectedAndClosesOpenRuns()
  {
    var sut = NewRunning();
    var run = sut.StartStepRun(Guid.NewGuid(), "PO", 1);

    sut.Reject("bad output");

    Assert.Equal(EExecutionStatus.Rejected, sut.Status);
    Assert.Equal("bad output", sut.ApprovalFeedback);
    Assert.NotNull(sut.CompletedAt);
    Assert.NotNull(run.EndedAt);
    Assert.NotNull(run.DurationSeconds);
  }

  [Fact]
  public void Resume_SetsRunningAndClearsFailure()
  {
    var sut = NewRunning();
    sut.Fail("boom");

    sut.Resume();

    Assert.Equal(EExecutionStatus.Running, sut.Status);
    Assert.Null(sut.FailureReason);
    Assert.Null(sut.CompletedAt);
  }

  // ---------- Complete ----------

  [Fact]
  public void Complete_SetsCompletedClosesRunsAndRaisesEvent()
  {
    var sut = NewRunning();
    var run = sut.StartStepRun(Guid.NewGuid(), "PO", 1);

    sut.Complete();

    Assert.Equal(EExecutionStatus.Completed, sut.Status);
    Assert.NotNull(sut.CompletedAt);
    Assert.NotNull(run.EndedAt);
    Assert.Contains(sut.DomainEvents, e => e is WorkflowCompletedEvent);
  }

  [Fact]
  public void Complete_WhenRejected_IsNoOp()
  {
    var sut = NewRunning();
    sut.Reject("x");

    sut.Complete();

    Assert.Equal(EExecutionStatus.Rejected, sut.Status);
  }

  [Fact]
  public void Complete_HookDriven_SetsVerdictAndEndedAt()
  {
    var sut = NewRunning();
    var t = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc);

    sut.Complete(t, "ENTREGUE");

    Assert.Equal(EExecutionStatus.Completed, sut.Status);
    Assert.Equal(t, sut.CompletedAt);
    Assert.Equal("ENTREGUE", sut.FinalVerdict);
    Assert.Contains(sut.DomainEvents, e => e is WorkflowCompletedEvent);
  }

  [Fact]
  public void Complete_HookDriven_WhenRejected_IsNoOp()
  {
    var sut = NewRunning();
    sut.Reject("x");

    sut.Complete(DateTime.UtcNow, "v");

    Assert.Equal(EExecutionStatus.Rejected, sut.Status);
    Assert.Null(sut.FinalVerdict);
  }

  // ---------- Fail ----------

  [Fact]
  public void Fail_SetsFailedWithReasonAndRaisesEvent()
  {
    var sut = NewRunning();
    var run = sut.StartStepRun(Guid.NewGuid(), "PO", 1);

    sut.Fail("boom");

    Assert.Equal(EExecutionStatus.Failed, sut.Status);
    Assert.Equal("boom", sut.FailureReason);
    Assert.NotNull(sut.CompletedAt);
    Assert.NotNull(run.EndedAt);
    Assert.Contains(sut.DomainEvents, e => e is WorkflowCompletedEvent);
  }

  [Fact]
  public void Fail_HookDriven_SetsFieldsAndRaisesEvent()
  {
    var sut = NewRunning();
    var t = new DateTime(2026, 1, 3, 0, 0, 0, DateTimeKind.Utc);

    sut.Fail(t, "boom", "BLOQUEADO");

    Assert.Equal(EExecutionStatus.Failed, sut.Status);
    Assert.Equal("boom", sut.FailureReason);
    Assert.Equal("BLOQUEADO", sut.FinalVerdict);
    Assert.Equal(t, sut.CompletedAt);
    Assert.Contains(sut.DomainEvents, e => e is WorkflowCompletedEvent);
  }

  // ---------- Cancel ----------

  [Fact]
  public void Cancel_SetsCancelledAndClosesOpenRuns()
  {
    var sut = NewRunning();
    var run = sut.StartStepRun(Guid.NewGuid(), "PO", 1);

    sut.Cancel();

    Assert.Equal(EExecutionStatus.Cancelled, sut.Status);
    Assert.NotNull(sut.CompletedAt);
    Assert.NotNull(run.EndedAt);
  }

  // ---------- Duration ----------

  [Fact]
  public void Duration_WhenCompleted_UsesCompletedMinusStarted()
  {
    var started = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    var sut = WorkflowExecution.RegisterTracking(
      WorkflowId.CreateNew(), Guid.NewGuid(), "n", "w", started);

    sut.Complete(started.AddHours(1), null);

    Assert.Equal(TimeSpan.FromHours(1), sut.Duration);
  }

  [Fact]
  public void Duration_WhenNotCompleted_IsNonNegative()
  {
    var sut = NewRunning();

    Assert.True(sut.Duration >= TimeSpan.Zero);
  }

  [Fact]
  public void Fail_MarksOpenStepRunAsFailed()
  {
    var sut = NewRunning();
    sut.StartStepRun(Guid.NewGuid(), "ExpertDeveloper", 4);

    sut.Fail("boom");

    var run = Assert.Single(sut.StepRuns);
    Assert.True(run.Failed);
    Assert.NotNull(run.EndedAt);
  }

  [Fact]
  public void Complete_DoesNotMarkOpenStepRunAsFailed()
  {
    var sut = NewRunning();
    sut.StartStepRun(Guid.NewGuid(), "ExpertDeveloper", 4);

    sut.Complete();

    var run = Assert.Single(sut.StepRuns);
    Assert.False(run.Failed);
    Assert.NotNull(run.EndedAt);
  }

  [Fact]
  public void Issue_DerivesFromActivityNamePrefix()
  {
    var sut = NewRunning();

    Assert.Equal("DRH-1", sut.Issue);
  }
}
