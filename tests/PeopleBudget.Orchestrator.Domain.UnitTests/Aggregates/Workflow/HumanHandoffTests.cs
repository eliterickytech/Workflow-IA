using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Workflow;

public class HumanHandoffTests
{
  [Fact]
  public void ABranchCanFinishWhileItsPeerAwaitsApproval_ButCannotStartAnUnrelatedResult()
  {
    var execution = Create();
    var backend = execution.StartStepRun(null, "ExpertDeveloper", 2);
    execution.StartStepRun(null, "FrontendSpecialist", 3);
    execution.AddStepResult(AgentId.CreateNew(), "ExpertDeveloper", 2, 7, 0m, "Backend concluido");
    execution.EndStepRun(null, "ExpertDeveloper", 2);
    execution.AwaitHumanHandoff(new(2, backend.Id, "ExpertDeveloper", [4], 2, "Backend concluido", EStepVerdict.Delivered, "Aprovar"));
    execution.AddStepResult(AgentId.CreateNew(), "FrontendSpecialist", 3, 11, 0m, "Frontend concluido");
    Assert.Equal(18, execution.TotalTokens);
    Assert.Equal(EExecutionStatus.AwaitingApproval, execution.Status);
    Assert.Throws<DomainException>(() => execution.AddStepResult(AgentId.CreateNew(), "CodeReviewer", 5, 1, 0m, "Indevido"));
    execution.Reject("Interromper");
    Assert.Throws<DomainException>(() => execution.AddStepResult(AgentId.CreateNew(), "FrontendSpecialist", 3, 1, 0m, "Atrasado"));
  }

  [Fact]
  public void FrontendAdjustmentReturnsToFrontendInsteadOfTheFirstBackendStep()
  {
    var workflow = WorkflowAggregate.Create("Misto", "", EWorkflowType.Simple, EWorkflowContext.Backend, Guid.NewGuid());
    workflow.AddStep(AgentId.CreateNew(), "ExpertDeveloper", 4);
    workflow.AddStep(AgentId.CreateNew(), "FrontendSpecialist", 5);
    workflow.AddStep(AgentId.CreateNew(), "CodeReviewer", 6);
    workflow.RequireHumanHandoffs();
    var execution = WorkflowExecution.Start(workflow.Id, "s", "DRH-808", []);
    execution.StartStepRun(null, "FrontendSpecialist", 5);
    execution.EndStepRun(null, "FrontendSpecialist", 5);
    execution.AwaitApproval("Revisar plano frontend", 5);
    Assert.True(execution.RestoreLegacyHumanHandoff(workflow, 5));
    Assert.Equal(5, execution.PendingHumanHandoff!.AdjustmentStepOrder);
    execution.RequestAdjustment("Corrigir as tarefas da interface");
    Assert.Equal(new[] { 5 }, execution.AwaitingStepOrders);
  }

  private static WorkflowAggregate LegacyWorkflow()
  {
    var workflow = WorkflowAggregate.Create("Basico Backend", "", EWorkflowType.Simple, EWorkflowContext.Backend, Guid.NewGuid());
    workflow.AddStep(AgentId.CreateNew(), "ExpertDeveloper", 4);
    workflow.AddStep(AgentId.CreateNew(), "CodeReviewer", 5);
    workflow.AddStep(AgentId.CreateNew(), "ProductOwnerFinal", 6);
    workflow.RequireHumanHandoffs();
    return workflow;
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void LegacyBlockedPauseApprovesNextStageWhileAdjustmentRepeatsOnlyOnRequest(bool approve)
  {
    var workflow = LegacyWorkflow();
    var execution = WorkflowExecution.Start(workflow.Id, "s", "DRH-1", []);
    var run = execution.StartStepRun(null, "ExpertDeveloper", 4);
    execution.AddStepResult(AgentId.CreateNew(), "ExpertDeveloper", 4, 123, 0m, "Testes verdes, parecer pendente", EStepVerdict.Blocked);
    execution.EndStepRun(null, "ExpertDeveloper", 4);
    execution.AwaitApproval("Parecer MongoDB pendente", 4);
    Assert.True(execution.RestoreLegacyHumanHandoff(workflow, 4));
    Assert.False(execution.RestoreLegacyHumanHandoff(workflow, 4));
    Assert.Equal(run.Id, execution.PendingHumanHandoff!.StepRunId);
    Assert.Equal("Testes verdes, parecer pendente", execution.PendingHumanHandoff.Output);
    if (approve) execution.Approve("Continuar", Guid.NewGuid());
    else execution.RequestAdjustment("Revisar parecer");
    Assert.Equal(new[] { approve ? 5 : 4 }, execution.AwaitingStepOrders);
    Assert.Single(execution.StepRuns);
    Assert.Equal(123, execution.TotalTokens);
  }

  [Fact]
  public void LegacyInitialApprovalCannotSkipAnAgentThatHasNotRun()
  {
    var workflow = LegacyWorkflow();
    var execution = WorkflowExecution.Start(workflow.Id, "s", "DRH-1", []);
    execution.AwaitApproval("Aprovar inicio", 4);
    Assert.False(execution.RestoreLegacyHumanHandoff(workflow, 4));
    execution.Approve("Iniciar", Guid.NewGuid());
    Assert.Equal(new[] { 4 }, execution.AwaitingStepOrders);
    Assert.True(execution.ApprovalBypassed);
    Assert.Empty(execution.HumanHandoffApprovals);
  }

  [Fact]
  public void LegacyUpgradeAtFinalStagePreservesPriorHistoryWithoutInventingHumanApprovals()
  {
    var workflow = LegacyWorkflow();
    var execution = WorkflowExecution.Start(workflow.Id, "s", "DRH-1", []);
    execution.StartStepRun(null, "ExpertDeveloper", 4, DateTime.UtcNow.AddMinutes(-2));
    execution.AddStepResult(AgentId.CreateNew(), "ExpertDeveloper", 4, 20, 0m, "Parecer desfavoravel", EStepVerdict.Blocked);
    execution.EndStepRun(null, "ExpertDeveloper", 4);
    execution.StartStepRun(null, "ProductOwnerFinal", 6);
    execution.EndStepRun(null, "ProductOwnerFinal", 6);
    execution.AwaitApproval("Encerrar com pendencias", 6);
    Assert.True(execution.RestoreLegacyHumanHandoff(workflow, 6));
    execution.Approve("Encerrar", Guid.NewGuid());
    execution.Resume();
    execution.Complete();
    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Equal("BLOQUEADO", execution.FinalVerdict);
    Assert.Equal(6, Assert.Single(execution.HumanHandoffApprovals).Handoff.StepOrder);
    Assert.Equal(2, execution.StepRuns.Count);
  }

  private static WorkflowExecution Create()
  {
    var execution = WorkflowExecution.Start(WorkflowId.CreateNew(), "s", "DRH-1", []);
    execution.RequireHumanHandoffs();
    return execution;
  }

  private static HumanHandoffCheckpoint Pause(WorkflowExecution execution, int order,
    List<int> next, EStepVerdict verdict = EStepVerdict.Delivered)
  {
    var run = execution.StartStepRun(null, "Dev", order);
    execution.EndStepRun(null, "Dev", order);
    var checkpoint = new HumanHandoffCheckpoint(order, run.Id, "Dev", next, 1, "saida", verdict, "pendencia");
    execution.AwaitHumanHandoff(checkpoint);
    return checkpoint;
  }

  [Fact]
  public void Approve_WithPendingTechnicalRejection_AdvancesAndAuditsHumanIdentity()
  {
    var execution = Create();
    var handoff = Pause(execution, 1, [2], EStepVerdict.Blocked);
    var actor = Guid.NewGuid();
    execution.Approve("Continuar com as pendencias", actor);
    Assert.Equal(new[] { 2 }, execution.AwaitingStepOrders);
    Assert.False(execution.ApprovalBypassed);
    Assert.Null(execution.PendingHumanHandoff);
    var approval = Assert.Single(execution.HumanHandoffApprovals);
    Assert.Equal(actor, approval.DecidedBy);
    Assert.Equal(handoff, approval.Handoff);
    Assert.False(execution.HumanFinalApproval);
  }

  [Fact]
  public void Approve_WithoutHumanIdentity_DoesNotAdvance()
  {
    var execution = Create();
    Pause(execution, 1, [2]);
    Assert.Throws<DomainException>(() => execution.Approve());
    Assert.Equal(new[] { 1 }, execution.AwaitingStepOrders);
    Assert.Empty(execution.HumanHandoffApprovals);
  }

  [Fact]
  public void Adjustment_ReturnsToImplementationAndKeepsFeedback()
  {
    var execution = Create();
    Pause(execution, 2, [3], EStepVerdict.Adjust);
    execution.RequestAdjustment("Corrigir o teste");
    Assert.Equal(new[] { 1 }, execution.AwaitingStepOrders);
    Assert.Equal("Corrigir o teste", execution.ConsumeApprovalFeedback());
    Assert.False(execution.HumanFinalApproval);
    Assert.Empty(execution.HumanHandoffApprovals);
  }

  [Fact]
  public void Complete_RequiresFinalHumanApprovalAndPreservesTechnicalRejection()
  {
    var execution = Create();
    Pause(execution, 1, [], EStepVerdict.Blocked);
    Assert.Throws<DomainException>(() => execution.Complete());
    execution.Approve("Encerrar com pendencias", Guid.NewGuid());
    execution.Resume();
    execution.Complete();
    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Equal(StepVerdictReader.ExternalName(EStepVerdict.Blocked), execution.FinalVerdict);
  }

  [Fact]
  public void Complete_NewRunInvalidatesPreviousApproval()
  {
    var execution = Create();
    Pause(execution, 1, []);
    execution.Approve("aprovado", Guid.NewGuid());
    execution.Resume();
    execution.StartStepRun(null, "Dev", 1);
    execution.EndStepRun(null, "Dev", 1);
    Assert.False(execution.HasHumanApprovalForLatestRun(1));
    Assert.Throws<DomainException>(() => execution.Complete());
  }
}
