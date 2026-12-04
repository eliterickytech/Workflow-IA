using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

public class HumanHandoffPersistenceTests
{
  [Fact]
  public void RoundTripPreservesLegacyPolicyBoundaryAndPreparedForwardTarget()
  {
    MongoClassMapRegistration.Register();
    var workflow = Workflow.Create("Backend", "", EWorkflowType.Simple, EWorkflowContext.Backend, Guid.NewGuid());
    workflow.AddStep(AgentId.CreateNew(), "ExpertDeveloper", 4);
    workflow.AddStep(AgentId.CreateNew(), "CodeReviewer", 5);
    workflow.RequireHumanHandoffs();
    var execution = WorkflowExecution.Start(workflow.Id, "s", "DRH-1", []);
    var run = execution.StartStepRun(null, "ExpertDeveloper", 4);
    execution.EndStepRun(null, "ExpertDeveloper", 4);
    execution.AwaitApproval("Parecer pendente", 4);
    execution.RestoreLegacyHumanHandoff(workflow, 4);
    var restored = BsonSerializer.Deserialize<WorkflowExecution>(execution.ToBson());
    Assert.NotNull(restored.HumanHandoffPolicyStartedAt);
    Assert.Equal(new[] { 5 }, restored.PendingHumanHandoff!.NextStepOrders);
    Assert.Equal(run.Id, restored.PendingHumanHandoff.StepRunId);
    restored.Approve("Prosseguir", Guid.NewGuid());
    Assert.Equal(new[] { 5 }, restored.AwaitingStepOrders);
  }

  [Fact]
  public void RoundTrip_PreservesPendingHandoffAndHumanApprovalAudit()
  {
    MongoClassMapRegistration.Register();
    var execution = WorkflowExecution.Start(WorkflowId.CreateNew(), "s", "DRH-1", []);
    execution.RequireHumanHandoffs();
    var run = execution.StartStepRun(null, "Dev", 1);
    execution.EndStepRun(null, "Dev", 1);
    execution.RecordTechnicalAdvisory(1, "Teste reprovado", "tests");
    execution.AwaitHumanHandoff(new(1, run.Id, "Dev", [], 1, "saida", EStepVerdict.Adjust, "pendencias",
      new Dictionary<string, IReadOnlyList<string>> { ["parecer"] = new[] { "ajustar" } }));

    var pending = BsonSerializer.Deserialize<WorkflowExecution>(execution.ToBson());
    Assert.True(pending.HumanHandoffsRequired);
    Assert.Equal(run.Id, pending.PendingHumanHandoff!.StepRunId);
    Assert.Equal("ajustar", Assert.Single(pending.PendingHumanHandoff.Fields!["parecer"]));
    Assert.Single(pending.TechnicalAdvisories);
    var human = Guid.NewGuid();
    pending.Approve("Continuar", human);

    var approved = BsonSerializer.Deserialize<WorkflowExecution>(pending.ToBson());
    Assert.Null(approved.PendingHumanHandoff);
    Assert.True(approved.HumanFinalApproval);
    Assert.Equal(human, Assert.Single(approved.HumanHandoffApprovals).DecidedBy);
    Assert.True(approved.HasHumanApprovalForLatestRun(1));
  }
}
