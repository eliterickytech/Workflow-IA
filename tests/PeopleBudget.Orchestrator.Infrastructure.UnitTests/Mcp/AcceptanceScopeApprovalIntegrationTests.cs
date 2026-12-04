using MongoDB.Bson;
using PeopleBudget.Orchestrator.Application.Commands.Executions.Gates;
using PeopleBudget.Orchestrator.Application.Interfaces.Activities;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Infrastructure.Workspace;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Mcp;

[Collection("mongo")]
public sealed class AcceptanceScopeApprovalIntegrationTests(MongoFixture fixture)
{
  [Fact]
  public async Task FrontendHumanGateApprovesOnlyItsOwnPlanAndResumesItsOwnStep()
  {
    fixture.Reset<BsonDocument>(MongoExecutionChecklistRepository.CollectionName);
    var now = DateTime.UtcNow;
    var execution = WorkflowExecution.RegisterTracking(WorkflowId.CreateNew(), Guid.NewGuid(), "DRH-808 - Jornada", "basic", now);
    var workflow = Workflow.Create("Frontend", "", EWorkflowType.Simple, EWorkflowContext.Frontend, Guid.NewGuid());
    workflow.AddStep(AgentId.CreateNew(), "FrontendSpecialist", 5);
    execution.SnapshotPlan(workflow.Steps);
    execution.RequireHumanHandoffs();
    var run = execution.StartStepRun(null, "FrontendSpecialist", 5);
    var executions = Substitute.For<IWorkflowExecutionRepository>();
    executions.GetByIdAsync(execution.Id, Arg.Any<CancellationToken>()).Returns(execution);
    var repository = new MongoExecutionChecklistRepository(fixture.Database);
    await repository.TryAddAsync(ExecutionChecklist.Create(execution.Id, execution.ActivityId, "DRH-808", ["Campo na tela", "Contrato exclusivo backend"], now));
    var root = Directory.CreateTempSubdirectory().FullName;
    try
    {
      var workspace = new ExecutionWorkspaceInfo(root, root, root, "DRH-808", root, root, root) { SubProjectName = "UI" };
      execution.SetWorkspace(workspace);
      var service = new ExecutionChecklistService(repository, executions, planWriter: new ExecutionChecklistPlanWriter());
      await service.RegisterAgentWorkspaceAsync(execution.Id, 5, run.Id, workspace);
      await service.SetAgentPlanAsync(execution.Id, 5, run.Id, [new("ac-1", ["Implementar campo e teste da interface"])], null);
      var requested = await service.CheckStageAsync(execution.Id, 5, run.Id, "acceptance-plan", "Plano da interface conferido", false);
      var scope = requested.Stages!.Single().AcceptanceScope!;
      execution.EndStepRun(null, "FrontendSpecialist", 5);
      execution.AwaitHumanHandoff(new(5, run.Id, "FrontendSpecialist", [5], 5, "Plano frontend pronto", EStepVerdict.None,
        "Aprovar frontend", CheckpointKind: "acceptance-plan"));
      var gate = ExecutionGate.Request(execution.Id, execution.ActivityId, "step-5-acceptance-plan",
        System.Text.Json.JsonSerializer.Serialize(new { kind = "acceptance-plan", scopeId = scope.Id }), "runtime", 5);
      var gates = Substitute.For<IExecutionGateRepository>();
      gates.GetByIdAsync(gate.Id, Arg.Any<CancellationToken>()).Returns(gate);
      var handler = new DecideExecutionGateCommandHandler(gates, executions, Substitute.For<IActivityExecutionSync>(), Substitute.For<IGateNotifier>(), checklist: service);
      var actor = Guid.NewGuid();
      await handler.Handle(new(gate.Id, "approved", "Aprovar somente a interface", actor, ["ac-1"]), default);
      var persisted = (await repository.GetByExecutionAsync(execution.Id))!;
      Assert.Equal(actor, persisted.CurrentAcceptanceScope(5)!.ApprovedBy);
      Assert.Equal(new[] { "ac-1" }, gate.ApprovedCriterionIds);
      Assert.Equal(new[] { 5 }, execution.AwaitingStepOrders);
      Assert.Equal(EExecutionStatus.Pending, execution.Status);
      var plan = File.ReadAllText(Path.Combine(root, ExecutionChecklist.AgentPlanPath(5, "FrontendSpecialist")));
      Assert.Contains("Campo na tela", plan);
      Assert.DoesNotContain("Contrato exclusivo backend", plan);
      Assert.False(persisted.IsCriterionComplete("ac-2"));
    }
    finally { Directory.Delete(root, true); }
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public async Task RealHumanGatePersistsFourApprovedCasAndResumesDeveloperWithoutAcceptingTheFifth(bool planGate)
  {
    fixture.Reset<BsonDocument>(MongoExecutionChecklistRepository.CollectionName);
    var now = DateTime.UtcNow;
    var execution = WorkflowExecution.RegisterTracking(WorkflowId.CreateNew(), Guid.NewGuid(), "DRH-1 - Exportacao", "basic", now);
    var workflow = Workflow.Create("Backend", "", EWorkflowType.Simple, EWorkflowContext.Backend, Guid.NewGuid());
    workflow.AddStep(AgentId.CreateNew(), "ExpertDeveloper", 4);
    execution.SnapshotPlan(workflow.Steps);
    execution.RequireHumanHandoffs();
    var run = execution.StartStepRun(null, "ExpertDeveloper", 4);
    var executions = Substitute.For<IWorkflowExecutionRepository>();
    executions.GetByIdAsync(execution.Id, Arg.Any<CancellationToken>()).Returns(execution);
    var repository = new MongoExecutionChecklistRepository(fixture.Database);
    var checklist = ExecutionChecklist.Create(execution.Id, execution.ActivityId, "DRH-1",
      Enumerable.Range(1, 5).Select(i => $"CA-0{i}: criterio {i}").ToList(), now);
    checklist.EnableStagePolicy();
    for (var i = 2; i <= 5; i++) checklist.Check($"ac-{i}", "Criterio implementado e testado no diff", "agent", now);
    await repository.TryAddAsync(checklist);
    var output = Path.Combine(Path.GetTempPath(), $"acceptance-scope-{Guid.NewGuid():N}");
    Directory.CreateDirectory(output);
    execution.SetWorkspace(new(output, output, output, "DRH-1", output, output, DeliverablesPath: output));
    var service = new ExecutionChecklistService(repository, executions, planWriter: new ExecutionChecklistPlanWriter());
    try
    {
      await service.CheckStageAsync(execution.Id, 4, run.Id, "branch", "Branch DRH-1 conferida na origem correta", false);
      var requested = await service.CheckStageAsync(execution.Id, 4, run.Id, "acceptance-plan", "Plano com os cinco criterios conferido", false);
      Assert.Null(requested.AcceptanceScope!.ApprovedAt);
      var scopeId = requested.AcceptanceScope.Id;
      execution.EndStepRun(null, "ExpertDeveloper", 4);
      execution.AwaitHumanHandoff(new(4, run.Id, "ExpertDeveloper", planGate ? [4] : [5], 4, "Plano pronto", EStepVerdict.None,
        "Aprovar plano", CheckpointKind: planGate ? "acceptance-plan" : null));
      var gate = ExecutionGate.Request(execution.Id, execution.ActivityId, planGate ? "step-4-acceptance-plan" : "step-4",
        planGate ? System.Text.Json.JsonSerializer.Serialize(new { kind = "acceptance-plan", scopeId }) : "Quatro CAs implementados; CA-01 pendente", "runtime", 4);
      var gates = Substitute.For<IExecutionGateRepository>();
      gates.GetByIdAsync(gate.Id, Arg.Any<CancellationToken>()).Returns(gate);
      var handler = new DecideExecutionGateCommandHandler(gates, executions, Substitute.For<IActivityExecutionSync>(), Substitute.For<IGateNotifier>(), checklist: service);
      var actor = Guid.NewGuid();
      await Assert.ThrowsAsync<DomainException>(() => handler.Handle(new(gate.Id, "approved", "Selecao invalida", actor, ["ac-99"]), default));
      Assert.Equal(EGateStatus.Pending, gate.Status);
      Assert.Null((await repository.GetByExecutionAsync(execution.Id))!.CurrentAcceptanceScope()!.ApprovedAt);
      await handler.Handle(new(gate.Id, "approved", "Seguir com os quatro implementados", actor,
        planGate ? ["ac-2", "ac-3", "ac-4", "ac-5"] : null), default);
      Assert.Equal(new[] { 4 }, execution.AwaitingStepOrders);
      Assert.Equal(EExecutionStatus.Pending, execution.Status);
      Assert.Equal(4, gate.ApprovedCriterionIds!.Count);
      var persisted = (await repository.GetByExecutionAsync(execution.Id))!;
      Assert.Equal(actor, persisted.CurrentAcceptanceScope()!.ApprovedBy);
      Assert.Equal(gate.Id, persisted.CurrentAcceptanceScope()!.GateId);
      Assert.Equal(BsonBinarySubType.UuidLegacy, persisted.ToBsonDocument()["acceptanceScopes"][0]["approvedBy"].AsBsonBinaryData.SubType);
      Assert.False(persisted.Items.Single(i => i.Id == "ac-1").Checked);
      Assert.False(persisted.IsCriterionInApprovedScope("ac-1"));
      Assert.True(execution.TryClaim("test-worker", DateTime.UtcNow));
      var resumed = execution.StartStepRun(null, "ExpertDeveloper", 4);
      var beforeDiff = (await service.EnsureAsync(execution.Id))!;
      Assert.True(beforeDiff.Stages![0].Items.Single(i => i.Id == "acceptance-plan").Checked);
      await service.CheckStageAsync(execution.Id, 4, resumed.Id, "diff-check", "Conferidos somente os quatro CAs aprovados pelo humano", false);
      var afterDiff = (await service.EnsureAsync(execution.Id))!;
      Assert.True(afterDiff.Stages![0].Items.Single(i => i.Id == "diff-check").Checked);
      Assert.False(afterDiff.Items.Single(i => i.Id == "ac-1").InApprovedScope);
      var plan = await File.ReadAllTextAsync(Path.Combine(output, "plan.md"));
      Assert.Contains("ac-2, ac-3, ac-4, ac-5", plan);
      Assert.Contains("Fora do escopo aprovado pelo humano", plan);
      Assert.Contains(actor.ToString(), plan);
      Assert.Equal(2, execution.StepRuns.Count);
    }
    finally { Directory.Delete(output, recursive: true); }
  }
}
