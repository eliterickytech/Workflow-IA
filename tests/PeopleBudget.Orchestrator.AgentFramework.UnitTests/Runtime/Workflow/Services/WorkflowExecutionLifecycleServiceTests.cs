using NSubstitute.ExceptionExtensions;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Services;
using PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Executors;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using WorkflowExecutionAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowExecution;
using ExecutionWorkspaceInfoAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.ExecutionWorkspaceInfo;

using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Services;

// Cobre o servico de ciclo de vida: resolucao de workspace, materializacao de
// branch, gates de build/test, aplicacao de implementacao, escrita de artefato,
// destilacao de memoria e persistencia. Todas as deps de I/O sao mockadas
// (exceto SaveStepOutputArtifact que grava em diretorio temporario real).
public class WorkflowExecutionLifecycleServiceTests
{
  [Fact]
  public async Task FailedPlanSynchronizationCannotChangeAnAlreadyPersistedTerminalVerdict()
  {
    var execution = NewExecution();
    execution.Fail("Entrega bloqueada");
    var checklist = Substitute.For<IExecutionChecklistService>();
    checklist.SynchronizePlanAsync(execution.Id, Arg.Any<CancellationToken>()).ThrowsAsync(new IOException("Arquivo ocupado"));
    var sut = new WorkflowExecutionLifecycleService(_executionRepository, _workspaceResolver, _gitMaterializer, _implementationRunner,
      _buildRunner, _testRunner, _memoryDistiller, Microsoft.Extensions.Logging.Abstractions.NullLogger<WorkflowExecutionLifecycleService>.Instance,
      checklist: checklist);
    await sut.PersistAsync(execution, CancellationToken.None);
    Assert.Equal(Domain.Enums.EExecutionStatus.Failed, execution.Status);
    Assert.Contains(execution.Actions, action => action.ActionType == "checklist.plan" && action.Status == "Failed");
  }
  [Fact]
  public async Task IncompleteStageEscalatesWithoutRepeatingImplementation()
  {
    var execution = NewExecution();
    var checklist = Substitute.For<IExecutionChecklistService>();
    checklist.EnsureStageCompleteAsync(execution.Id, 4, Arg.Any<CancellationToken>())
      .ThrowsAsync(new ExecutionChecklistPendingException("Checklist do agente incompleto", ["4/diff-check"]));
    var sut = new WorkflowExecutionLifecycleService(_executionRepository, _workspaceResolver, _gitMaterializer, _implementationRunner,
      _buildRunner, _testRunner, _memoryDistiller, Microsoft.Extensions.Logging.Abstractions.NullLogger<WorkflowExecutionLifecycleService>.Instance,
      checklist: checklist);
    await Assert.ThrowsAsync<StepDeliveryException>(() => sut.ValidateStageChecklistAsync(execution, 4, CancellationToken.None));
    await _implementationRunner.DidNotReceiveWithAnyArgs().RunAsync(default!, default!, default);
  }
  [Fact]
  public async Task ImplementationCannotAdvanceWithoutRegisteredTasksEvenWhenAcceptanceCriteriaExist()
  {
    var execution = NewExecution();
    var checklist = Substitute.For<IExecutionChecklistService>();
    checklist.EnsureAsync(execution.Id, Arg.Any<CancellationToken>()).Returns(new Application.DTOs.ExecutionChecklistDto(
      execution.Id, "DRH-1", "Issue", false, 1, DateTime.UtcNow,
      [new("ac-1", "Criterion", false, "Arquivo completo", 100, false, null, null, null)]));
    var sut = new WorkflowExecutionLifecycleService(_executionRepository, _workspaceResolver, _gitMaterializer, _implementationRunner,
      _buildRunner, _testRunner, _memoryDistiller, Microsoft.Extensions.Logging.Abstractions.NullLogger<WorkflowExecutionLifecycleService>.Instance,
      checklist: checklist, deliveryWorkspace: Substitute.For<IRepositoryDeliveryWorkspaceResolver>());
    var error = await Assert.ThrowsAsync<StepDeliveryException>(() => sut.ValidateImplementationAsync(execution, "ExpertDeveloper", 4,
      Workspace(), new Dictionary<string, IReadOnlyList<string>> { ["repository_path"] = ["checkout"] }, CancellationToken.None));
    Assert.Contains("checklist_set_steps", error.Message);
    await _buildRunner.DidNotReceiveWithAnyArgs().RunAsync(default!, default);
  }

  private readonly IWorkflowExecutionRepository _executionRepository = Substitute.For<IWorkflowExecutionRepository>();
  private readonly IWorkspaceResolver _workspaceResolver = Substitute.For<IWorkspaceResolver>();
  private readonly IGitBranchWorkspaceMaterializer _gitMaterializer = Substitute.For<IGitBranchWorkspaceMaterializer>();
  private readonly IRepositoryImplementationRunner _implementationRunner = Substitute.For<IRepositoryImplementationRunner>();
  private readonly IRepositoryBuildRunner _buildRunner = Substitute.For<IRepositoryBuildRunner>();
  private readonly IRepositoryTestRunner _testRunner = Substitute.For<IRepositoryTestRunner>();
  private readonly IRagMemoryDistiller _memoryDistiller = Substitute.For<IRagMemoryDistiller>();

  [Fact]
  public async Task CurrentRevisionReceiptIsReusedAndCodeChangesRequireNewValidation()
  {
    var resolver = Substitute.For<IRepositoryDeliveryWorkspaceResolver>();
    resolver.ResolveAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(new RepositoryRevisionInfo(Workspace(), "first"));
    _buildRunner.RunAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>()).Returns(Result("Success"));
    _testRunner.RunAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>()).Returns(Result("Success"));
    var sut = new WorkflowExecutionLifecycleService(_executionRepository, _workspaceResolver, _gitMaterializer, _implementationRunner,
      _buildRunner, _testRunner, _memoryDistiller, Microsoft.Extensions.Logging.Abstractions.NullLogger<WorkflowExecutionLifecycleService>.Instance, deliveryWorkspace: resolver);
    var execution = NewExecution();
    var fields = new Dictionary<string, IReadOnlyList<string>> { ["repository_path"] = ["checkout"] };
    execution.AddStepResult(AgentId.CreateNew(), "ExpertDeveloper", 4, 10, 0m, "done", fields: fields);
    await sut.ValidateImplementationAsync(execution, "ExpertDeveloper", 4, Workspace(), fields, default, editedDirectly: true);
    execution.AddStepResult(AgentId.CreateNew(), "CodeReviewer", 5, 20, 0m, "approved", fields: new Dictionary<string, IReadOnlyList<string>> { ["verdict"] = ["ENTREGUE"] });
    await sut.RunRepositoryPostExecutionGatesAsync(execution, default);
    await _buildRunner.Received(1).RunAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>());
    resolver.ResolveAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(new RepositoryRevisionInfo(Workspace(), "changed"));
    await sut.RunRepositoryPostExecutionGatesAsync(execution, default);
    await _buildRunner.Received(2).RunAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>());
    Assert.Equal(2, execution.Actions.Count(a => a.ActionType == "repository.delivery" && a.Status == "Success"));
  }

  [Theory]
  [InlineData("Skipped", "Success")]
  [InlineData("Success", "Skipped")]
  [InlineData("Failed", "Success")]
  public async Task ImplementationRequiresActualBuildAndTestSuccess(string build, string tests)
  {
    var resolver = Substitute.For<IRepositoryDeliveryWorkspaceResolver>();
    resolver.ResolveAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(new RepositoryRevisionInfo(Workspace(), "revision-current"));
    _buildRunner.RunAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>()).Returns(Result(build));
    _testRunner.RunAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>()).Returns(Result(tests));
    var sut = new WorkflowExecutionLifecycleService(_executionRepository, _workspaceResolver, _gitMaterializer, _implementationRunner,
      _buildRunner, _testRunner, _memoryDistiller, Microsoft.Extensions.Logging.Abstractions.NullLogger<WorkflowExecutionLifecycleService>.Instance, deliveryWorkspace: resolver);
    var execution = NewExecution();
    await Assert.ThrowsAsync<StepDeliveryException>(() => sut.ValidateImplementationAsync(execution, "ExpertDeveloper", 4, Workspace(),
      new Dictionary<string, IReadOnlyList<string>> { ["repository_path"] = ["checkout"] }, CancellationToken.None, editedDirectly: true));
    Assert.Contains(execution.Actions, a => a.ActionType == "repository.delivery" && a.Status == "Failed");
    await _implementationRunner.DidNotReceiveWithAnyArgs().RunAsync(default!, default!, default);
  }

  private WorkflowExecutionLifecycleService CreateSut()
    => new(_executionRepository, _workspaceResolver, _gitMaterializer, _implementationRunner,
           _buildRunner, _testRunner, _memoryDistiller,
           Microsoft.Extensions.Logging.Abstractions.NullLogger<WorkflowExecutionLifecycleService>.Instance);

  private static WorkflowExecutionAggregate NewExecution()
    => WorkflowExecutionAggregate.Start(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());

  private static ExecutionWorkspaceInfoAggregate Workspace(string repositoryPath = "repo/path", string rootPath = "root/path")
    => new(rootPath, "src/repo", repositoryPath, "branch", "artifacts", "logs");

  private static RepositoryCommandResult Result(string status, string? error = null)
    => new("action", "target", status, status == "Failed" ? null : "out", error, DateTime.UtcNow, DateTime.UtcNow);

  // ── ResolveWorkspaceAsync ─────────────────────────────────────────────────

  [Fact]
  public async Task ResolveWorkspaceAsync_WithRepository_RecordsSuccessAndSetsWorkspace()
  {
    var execution = NewExecution();
    _workspaceResolver.ResolveAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<string>(), Arg.Any<UserId?>(), Arg.Any<CancellationToken>())
      .Returns(Workspace(repositoryPath: "repo/path"));
    var sut = CreateSut();

    await sut.ResolveWorkspaceAsync(execution, new[] { "P1" }, "act", null, CancellationToken.None);

    Assert.NotNull(execution.Workspace);
    Assert.Contains(execution.Actions, a => a.ActionType == "workspace.resolve" && a.Status == "Success");
    await _executionRepository.Received(1).UpdateAsync(execution, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ResolveWorkspaceAsync_WithoutRepository_RecordsPartial()
  {
    var execution = NewExecution();
    _workspaceResolver.ResolveAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<string>(), Arg.Any<UserId?>(), Arg.Any<CancellationToken>())
      .Returns(Workspace(repositoryPath: ""));
    var sut = CreateSut();

    await sut.ResolveWorkspaceAsync(execution, new[] { "P1" }, "act", null, CancellationToken.None);

    Assert.Contains(execution.Actions, a => a.ActionType == "workspace.resolve" && a.Status == "Partial");
  }

  [Fact]
  public async Task ResolveWorkspaceAsync_ResolverThrows_RecordsFailedAndDoesNotSetWorkspace()
  {
    var execution = NewExecution();
    _workspaceResolver.ResolveAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<string>(), Arg.Any<UserId?>(), Arg.Any<CancellationToken>())
      .ThrowsAsync(new InvalidOperationException("resolver boom"));
    var sut = CreateSut();

    await Assert.ThrowsAsync<InvalidOperationException>(() => sut.ResolveWorkspaceAsync(execution, new[] { "P1" }, "act", null, CancellationToken.None));

    Assert.Null(execution.Workspace);
    Assert.Contains(execution.Actions, a => a.ActionType == "workspace.resolve" && a.Status == "Failed");
    await _executionRepository.Received(1).UpdateAsync(execution, Arg.Any<CancellationToken>());
  }

  // ── MaterializeBranchAsync ────────────────────────────────────────────────

  [Fact]
  public async Task MaterializeBranchAsync_NoWorkspace_ReturnsWithoutMaterializing()
  {
    var execution = NewExecution();
    var sut = CreateSut();

    await sut.MaterializeBranchAsync(execution, CancellationToken.None);

    await _gitMaterializer.DidNotReceive().MaterializeAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task MaterializeBranchAsync_Success_RecordsAction()
  {
    var execution = NewExecution();
    execution.SetWorkspace(Workspace());
    _gitMaterializer.MaterializeAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>())
      .Returns(Result("Success"));
    var sut = CreateSut();

    await sut.MaterializeBranchAsync(execution, CancellationToken.None);

    await _gitMaterializer.Received(1).MaterializeAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>());
    Assert.NotEmpty(execution.Actions);
  }

  [Fact]
  public async Task MaterializeBranchAsync_ReturnsFailed_Throws()
  {
    var execution = NewExecution();
    execution.SetWorkspace(Workspace());
    _gitMaterializer.MaterializeAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>())
      .Returns(Result("Failed", "branch boom"));
    var sut = CreateSut();

    var ex = await Assert.ThrowsAsync<DomainException>(() => sut.MaterializeBranchAsync(execution, CancellationToken.None));
    Assert.Contains("branch boom", ex.Message);
  }

  [Fact]
  public async Task MaterializeBranchAsync_MaterializerThrows_RecordsFailedWithRootPathTarget()
  {
    var execution = NewExecution();
    execution.SetWorkspace(Workspace(repositoryPath: "", rootPath: "the-root"));
    _gitMaterializer.MaterializeAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>())
      .ThrowsAsync(new InvalidOperationException("mat boom"));
    var sut = CreateSut();

    var ex = await Assert.ThrowsAsync<DomainException>(() => sut.MaterializeBranchAsync(execution, CancellationToken.None));
    Assert.Contains("mat boom", ex.Message);
    Assert.Contains(execution.Actions, a => a.Status == "Failed" && a.Target == "the-root");
  }

  // ── RunRepositoryPostExecutionGatesAsync ──────────────────────────────────

  [Fact]
  public async Task RunGates_NoWorkspace_ReturnsWithoutRunning()
  {
    var execution = NewExecution();
    var sut = CreateSut();

    await sut.RunRepositoryPostExecutionGatesAsync(execution, CancellationToken.None);

    await _buildRunner.DidNotReceive().RunAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task RunGates_BuildFails_ThrowsBeforeTests()
  {
    var execution = NewExecution();
    execution.SetWorkspace(Workspace());
    _buildRunner.RunAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>())
      .Returns(Result("Failed", "build broke"));
    var sut = CreateSut();

    var ex = await Assert.ThrowsAsync<DomainException>(() => sut.RunRepositoryPostExecutionGatesAsync(execution, CancellationToken.None));
    Assert.Contains("build broke", ex.Message);
    await _testRunner.DidNotReceive().RunAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task RunGates_TestsFail_Throws()
  {
    var execution = NewExecution();
    execution.SetWorkspace(Workspace());
    _buildRunner.RunAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>()).Returns(Result("Success"));
    _testRunner.RunAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>()).Returns(Result("Failed", "tests broke"));
    var sut = CreateSut();

    var ex = await Assert.ThrowsAsync<DomainException>(() => sut.RunRepositoryPostExecutionGatesAsync(execution, CancellationToken.None));
    Assert.Contains("tests broke", ex.Message);
  }

  [Fact]
  public async Task RunGates_AllSucceed_DoesNotThrow()
  {
    var execution = NewExecution();
    execution.SetWorkspace(Workspace());
    _buildRunner.RunAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>()).Returns(Result("Success"));
    _testRunner.RunAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>()).Returns(Result("Success"));
    var sut = CreateSut();

    await sut.RunRepositoryPostExecutionGatesAsync(execution, CancellationToken.None);

    await _buildRunner.Received(1).RunAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>());
    await _testRunner.Received(1).RunAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>());
  }

  // ── ApplyImplementationAsync ──────────────────────────────────────────────

  [Fact]
  public async Task ApplyImplementationAsync_NoWorkspace_ReturnsWithoutRunning()
  {
    var execution = NewExecution();
    var sut = CreateSut();

    await sut.ApplyImplementationAsync(execution, "output", CancellationToken.None);

    await _implementationRunner.DidNotReceive().RunAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ApplyImplementationAsync_Success_DoesNotThrow()
  {
    var execution = NewExecution();
    execution.SetWorkspace(Workspace());
    _implementationRunner.RunAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(Result("Success"));
    var sut = CreateSut();

    await sut.ApplyImplementationAsync(execution, "output", CancellationToken.None);

    await _implementationRunner.Received(1).RunAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), "output", Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ApplyImplementationAsync_Failed_Throws()
  {
    var execution = NewExecution();
    execution.SetWorkspace(Workspace());
    _implementationRunner.RunAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns(Result("Failed", "impl broke"));
    var sut = CreateSut();

    var ex = await Assert.ThrowsAsync<DomainException>(() => sut.ApplyImplementationAsync(execution, "output", CancellationToken.None));
    Assert.Contains("impl broke", ex.Message);
  }

  // ── SaveStepOutputArtifact ────────────────────────────────────────────────

  [Theory]
  [InlineData(null)]
  [InlineData("results/code-reviewer.review-report.md")]
  public void CodeReviewIsWrittenToTheStableIssueFolder(string? legacyPath)
  {
    var tempRoot = Path.Combine(Path.GetTempPath(), "pb-code-review-" + Guid.NewGuid().ToString("N"));
    var deliverables = Path.Combine(tempRoot, "data", "workflowai", "out", "RIC-282");
    try
    {
      var execution = NewExecution();
      execution.SetWorkspace(new ExecutionWorkspaceInfoAggregate(tempRoot, "src", "repo", "RIC-282", "temporary", "logs", deliverables));
      var step = WorkflowStepReflectionFactory.CreateStep(1, AgentId.CreateNew(), agentName: "CodeReviewer", outputArtifactPath: legacyPath);
      const string report = "# Code Review\n\n- [x] CA-01: validado com evidencia repo/service.cs:10\n- [ ] CA-02: nao implementado\n";
      CreateSut().SaveStepOutputArtifact(execution, step, report, "RIC-282");
      var path = Path.Combine(deliverables, "code-review.md");
      Assert.Equal(report, File.ReadAllText(path));
      Assert.Equal(path, PeopleBudget.Orchestrator.Application.Services.StepArtifactPath.ResolveExisting(execution.Workspace, legacyPath, "RIC-282", "CodeReviewer"));
      Assert.Single(Directory.GetFiles(tempRoot, "*.md", SearchOption.AllDirectories));
      Assert.False(File.ReadAllBytes(path).Take(3).SequenceEqual(new byte[] { 239, 187, 191 }));
    }
    finally
    {
      if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
    }
  }

  [Fact]
  public void CodeReviewWithoutAStableFolderFailsExplicitly()
  {
    var execution = NewExecution();
    execution.SetWorkspace(Workspace());
    var step = WorkflowStepReflectionFactory.CreateStep(1, AgentId.CreateNew(), agentName: "CodeReviewer");
    Assert.Throws<DomainException>(() => CreateSut().SaveStepOutputArtifact(execution, step, "report", "RIC-282"));
  }

  [Fact]
  public void SaveStepOutputArtifact_NoArtifactPath_DoesNothing()
  {
    var execution = NewExecution();
    execution.SetWorkspace(Workspace());
    var step = WorkflowStepReflectionFactory.CreateStep(1, AgentId.CreateNew(), outputArtifactPath: null);
    var sut = CreateSut();

    // Nao deve lancar nem gravar nada (sem OutputArtifactPath).
    sut.SaveStepOutputArtifact(execution, step, "content", "ACT");
  }

  [Fact]
  public void SaveStepOutputArtifact_NoWorkspace_DoesNothing()
  {
    var execution = NewExecution();
    var step = WorkflowStepReflectionFactory.CreateStep(1, AgentId.CreateNew(), outputArtifactPath: "{Activity}/out.md");
    var sut = CreateSut();

    sut.SaveStepOutputArtifact(execution, step, "content", "ACT");
  }

  [Fact]
  public void SaveStepOutputArtifact_ValidPath_WritesFileResolvingActivityToken()
  {
    var tempRoot = Path.Combine(Path.GetTempPath(), "pb-artifact-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempRoot);
    try
    {
      var execution = NewExecution();
      execution.SetWorkspace(new ExecutionWorkspaceInfoAggregate("root", "src", "repo", "branch", tempRoot, "logs"));
      var step = WorkflowStepReflectionFactory.CreateStep(1, AgentId.CreateNew(), outputArtifactPath: "{Activity}/out.md");
      var sut = CreateSut();

      sut.SaveStepOutputArtifact(execution, step, "hello-content", "DRH-1");

      var expected = Path.Combine(tempRoot, "DRH-1", "out.md");
      Assert.True(File.Exists(expected));
      Assert.Equal("hello-content", File.ReadAllText(expected));
    }
    finally
    {
      Directory.Delete(tempRoot, recursive: true);
    }
  }

  // ── DistillMemoryAsync ────────────────────────────────────────────────────

  [Fact]
  public async Task DistillMemoryAsync_CancelledExecution_ReturnsWithoutDistilling()
  {
    var execution = NewExecution();
    execution.Cancel();
    var sut = CreateSut();

    await sut.DistillMemoryAsync(execution, CancellationToken.None);

    await _memoryDistiller.DidNotReceive().DistillAsync(Arg.Any<WorkflowExecutionAggregate>(), Arg.Any<CancellationToken>());
    Assert.DoesNotContain(execution.Actions, a => a.ActionType == "memory.distill");
  }

  [Fact]
  public async Task DistillMemoryAsync_Success_RecordsSuccessAction()
  {
    var execution = NewExecution();
    _memoryDistiller.DistillAsync(Arg.Any<WorkflowExecutionAggregate>(), Arg.Any<CancellationToken>())
      .Returns(new MemoryDistillationResult(1, "distilled summary"));
    var sut = CreateSut();

    await sut.DistillMemoryAsync(execution, CancellationToken.None);

    Assert.Contains(execution.Actions, a => a.ActionType == "memory.distill" && a.Status == "Success" && a.Output == "distilled summary");
  }

  [Fact]
  public async Task DistillMemoryAsync_DistillerThrows_RecordsFailedAction()
  {
    var execution = NewExecution();
    _memoryDistiller.DistillAsync(Arg.Any<WorkflowExecutionAggregate>(), Arg.Any<CancellationToken>())
      .ThrowsAsync(new InvalidOperationException("distill boom"));
    var sut = CreateSut();

    await sut.DistillMemoryAsync(execution, CancellationToken.None);

    Assert.Contains(execution.Actions, a => a.ActionType == "memory.distill" && a.Status == "Failed");
  }

  // ── PersistAsync ──────────────────────────────────────────────────────────

  [Fact]
  public async Task PersistAsync_DelegatesToRepositoryUpdate()
  {
    var execution = NewExecution();
    var sut = CreateSut();

    await sut.PersistAsync(execution, CancellationToken.None);

    await _executionRepository.Received(1).UpdateAsync(execution, Arg.Any<CancellationToken>());
  }

  // ── Checklist obrigatorio ─────────────────────────────────────────────────

  private WorkflowExecutionLifecycleService CreateSutWithChecklist(
    IExecutionChecklistService checklist, Application.Interfaces.Integrations.IDeliveryTrackerPublisher? tracker = null)
    => new(_executionRepository, _workspaceResolver, _gitMaterializer, _implementationRunner,
           _buildRunner, _testRunner, _memoryDistiller,
           Microsoft.Extensions.Logging.Abstractions.NullLogger<WorkflowExecutionLifecycleService>.Instance,
           tracker, checklist);

  [Fact]
  public async Task MaterializeBranchAsync_MontaChecklistEMarcaABranchCriadaPeloPortal()
  {
    var execution = NewExecution();
    execution.SetWorkspace(Workspace());
    _gitMaterializer.MaterializeAsync(Arg.Any<ExecutionWorkspaceInfoAggregate>(), Arg.Any<CancellationToken>()).Returns(Result("Success"));
    var checklist = Substitute.For<IExecutionChecklistService>();

    await CreateSutWithChecklist(checklist).MaterializeBranchAsync(execution, CancellationToken.None);

    await checklist.Received(1).EnsureAsync(execution.Id, Arg.Any<CancellationToken>());
    await checklist.Received(1).MarkSystemAsync(execution.Id, Domain.Enums.EChecklistItemKind.Branch,
      Arg.Is<string>(e => e.Contains("branch")), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task PublishDelivery_MarcaPrEComentarioEImpedeConclusaoComPendencia()
  {
    var execution = NewExecution();
    execution.Resume();
    var checklist = Substitute.For<IExecutionChecklistService>();
    checklist.EnsureCompleteAsync(execution.Id, Arg.Any<CancellationToken>())
      .ThrowsAsync(new ExecutionChecklistPendingException("falta ac-1", ["ac-1"]));
    var tracker = Substitute.For<Application.Interfaces.Integrations.IDeliveryTrackerPublisher>();
    tracker.PublishAsync(execution, Arg.Any<CancellationToken>()).Returns(new Application.Interfaces.Integrations.DeliveryTrackerPublication(
      Application.Interfaces.Integrations.EDeliveryTrackerOutcome.Created, "criado", "9001", ["https://pr/101"]));

    await Assert.ThrowsAsync<ExecutionChecklistPendingException>(() =>
      CreateSutWithChecklist(checklist, tracker).PublishDeliveryToTrackerAsync(execution, CancellationToken.None));

    await checklist.Received(1).MarkSystemAsync(execution.Id, Domain.Enums.EChecklistItemKind.PullRequest,
      Arg.Is<string>(e => e.Contains("https://pr/101")), Arg.Any<CancellationToken>());
    await checklist.Received(1).MarkSystemAsync(execution.Id, Domain.Enums.EChecklistItemKind.TrackerComment,
      Arg.Is<string>(e => e.Contains("9001")), Arg.Any<CancellationToken>());
    Assert.Contains(execution.Actions, a => a.ActionType == "checklist.verify" && a.Status == "Failed" && a.Error == "falta ac-1");
    Assert.Equal(Domain.Enums.EExecutionStatus.Running, execution.Status);
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task PublishDelivery_SemPublicacaoConfereUmaVezENaoConfundePendenciaComErroDeTracker(bool configured)
  {
    var execution = NewExecution();
    var checklist = Substitute.For<IExecutionChecklistService>();
    checklist.EnsureCompleteAsync(execution.Id, Arg.Any<CancellationToken>())
      .ThrowsAsync(new ExecutionChecklistPendingException("8 itens pendentes", ["branch"]));
    var tracker = configured ? Substitute.For<Application.Interfaces.Integrations.IDeliveryTrackerPublisher>() : null;
    tracker?.PublishAsync(execution, Arg.Any<CancellationToken>()).Returns(
      new Application.Interfaces.Integrations.DeliveryTrackerPublication(Application.Interfaces.Integrations.EDeliveryTrackerOutcome.Skipped, "Sem PR"));

    await Assert.ThrowsAsync<ExecutionChecklistPendingException>(() =>
      CreateSutWithChecklist(checklist, tracker).PublishDeliveryToTrackerAsync(execution, CancellationToken.None));

    await checklist.Received(1).EnsureCompleteAsync(execution.Id, Arg.Any<CancellationToken>());
    Assert.Single(execution.Actions.Where(action => action.ActionType == "checklist.verify"));
    Assert.DoesNotContain(execution.Actions, action => action.ActionType == "tracker.delivery-comment");
  }
}
