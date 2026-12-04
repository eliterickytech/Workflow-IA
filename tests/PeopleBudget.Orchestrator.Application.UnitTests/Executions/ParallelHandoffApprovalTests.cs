using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Commands.Executions;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Activities;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Executions;

public class ParallelHandoffApprovalTests
{
  [Theory]
  [InlineData(null)]
  [InlineData(3)]
  public async Task StepApprovalClosesOnlyTheSelectedGateEvenWhenTheLegacyCallerOmitsOrder(int? order)
  {
    var execution = WorkflowExecution.Start(WorkflowId.CreateNew(), "s", "DRH-808", []);
    execution.RequireHumanHandoffs();
    var gates = new List<ExecutionGate>();
    foreach (var stage in new[] { 2, 3 })
    {
      var name = stage == 2 ? "ExpertDeveloper" : "FrontendSpecialist";
      var run = execution.StartStepRun(null, name, stage);
      execution.EndStepRun(null, name, stage);
      execution.AwaitHumanHandoff(new(stage, run.Id, name, [4], stage, "Entrega pronta", EStepVerdict.Delivered, "Conferir"));
      gates.Add(ExecutionGate.Request(execution.Id, execution.ActivityId, $"step-{stage}", "Aprovar", "runtime", stage));
    }
    var executions = Substitute.For<IWorkflowExecutionRepository>();
    executions.GetByIdAsync(execution.Id, Arg.Any<CancellationToken>()).Returns(execution);
    var gateRepo = Substitute.For<IExecutionGateRepository>();
    gateRepo.ListByExecutionAsync(execution.Id, Arg.Any<CancellationToken>()).Returns(gates);
    var user = Substitute.For<ICurrentUserService>();
    user.IsAuthenticated.Returns(true);
    user.UserId.Returns(Guid.NewGuid());
    var handler = new ApproveExecutionStepCommandHandler(executions, gateRepo, Substitute.For<IActivityExecutionSync>(),
      Substitute.For<ILogger<ApproveExecutionStepCommandHandler>>(), user);
    await handler.Handle(new(execution.Id.ToString(), order, true, "Conferido"), default);
    Assert.Equal(order ?? 2, Assert.Single(gates.Where(g => g.Status == EGateStatus.Decided)).StepOrder);
    var remaining = Assert.Single(gates.Where(g => g.Status == EGateStatus.Pending));
    Assert.Equal(remaining.StepOrder, execution.PendingHumanHandoff!.StepOrder);
    Assert.Equal(EExecutionStatus.AwaitingApproval, execution.Status);
  }
}
