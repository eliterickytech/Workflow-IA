using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Workflow;

public class DeliveryOutcomeTests
{
  [Fact]
  public void LegacyParecerBlocksCompletionWithoutCompletedEvent()
  {
    var execution = WorkflowExecution.Start(WorkflowId.CreateNew(), "", "DRH-1", "", []);
    execution.AddStepResult(AgentId.CreateNew(), "ProductOwnerFinal", 5, 419343, 0, "REPROVADO",
      fields: new Dictionary<string, IReadOnlyList<string>> { ["parecer"] = ["ajustar"] });
    Assert.Throws<DomainException>(() => execution.Complete());
    Assert.Equal(EExecutionStatus.Running, execution.Status);
    Assert.Equal("AJUSTAR", execution.FinalVerdict);
    Assert.Null(execution.CompletedAt);
  }

  [Fact]
  public void NewAcceptedAttemptSupersedesOldRejectionAndPreservesTotalTokens()
  {
    var execution = WorkflowExecution.Start(WorkflowId.CreateNew(), "", "DRH-1", "", []);
    var agent = AgentId.CreateNew();
    execution.AddStepResult(agent, "PO", 5, 10, 0, "ajuste", verdict: EStepVerdict.Adjust);
    execution.AddStepResult(agent, "PO", 5, 20, 0, "aceito", verdict: EStepVerdict.Delivered);
    execution.Complete();
    Assert.Equal(EExecutionStatus.Completed, execution.Status);
    Assert.Equal("ENTREGUE", execution.FinalVerdict);
    Assert.Equal(30, execution.TotalTokens);
  }

  [Fact]
  public void GateDecisionCannotPrecedeRequestEvenWithClockSkew()
  {
    var gate = ExecutionGate.Request(Guid.NewGuid(), null, "step-4", null, "runtime");
    gate.Decide("approved", null, Guid.NewGuid(), gate.RequestedAt.AddSeconds(-4));
    Assert.Equal(gate.RequestedAt, gate.DecidedAt);
    Assert.True(gate.ClockSkewAdjusted);
    Assert.Equal(gate.RequestedAt.AddSeconds(-4), gate.ObservedDecidedAt);
  }
}
