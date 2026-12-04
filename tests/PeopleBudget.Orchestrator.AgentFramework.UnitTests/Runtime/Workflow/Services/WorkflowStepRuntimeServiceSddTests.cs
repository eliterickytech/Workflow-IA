using Microsoft.Extensions.AI;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Services;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.SpecRefinement;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Services;

public partial class WorkflowStepRuntimeServiceTests
{
  [Theory]
  [InlineData(79, false)]
  [InlineData(80, true)]
  [InlineData(100, true)]
  public async Task SddRequirementsReceivesRealDocumentAndUsesPortalCertainty(int certainty, bool reuse)
  {
    var project = Guid.NewGuid();
    var context = Context(NormalStep());
    typeof(Domain.Aggregates.Workflow.Workflow).GetProperty(nameof(Domain.Aggregates.Workflow.Workflow.CatalogKey))!.SetValue(context.Workflow, "sdd-simple");
    var execution = WorkflowExecution.RegisterTracking(context.Workflow.Id, Guid.NewGuid(), "DRH-808 - Extracao", "SDD", DateTime.UtcNow, projectId: project);
    context = context with { Agent = Agent.Create("RequirementsAnalyst", "", Guid.NewGuid()), Execution = execution };
    var repo = Substitute.For<ISpecRefinementRepository>();
    repo.GetByProjectIssueAsync(project, "DRH-808", ESpecRefinementMode.Business, Arg.Any<CancellationToken>()).Returns(
      new SpecRefinement { ProjectId = project, IssueKey = "DRH-808", Certainty = certainty, Artifact = "Cenario autorizado pelo cliente" });
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new AgentExecutionResult("maf", true, "Requisitos conferidos"));
    var sut = new WorkflowStepRuntimeService(_composer, _backendResolver, _mcpToolCatalog, _mcpClient, _groupChatExecutor,
      sddRefinement: new SddRefinementContext(repo));
    await sut.ExecuteAsync(context, default);
    var composeCall = _composer.ReceivedCalls().Single(c => c.GetMethodInfo().Name == "ComposeAsync");
    Assert.Equal(reuse, composeCall.GetArguments()[15]);
    var request = (AgentExecutionRequest)_backendResolver.ReceivedCalls().Single(c => c.GetMethodInfo().Name == "ExecuteAsync").GetArguments()[0]!;
    var text = string.Join("\n", request.Composed.Messages.Select(m => m.Text));
    Assert.Contains($"certeza={certainty}%", text);
    Assert.Contains("Cenario autorizado pelo cliente", text);
    Assert.Contains(reuse ? "Nao reescreva" : "complete o refinamento", text);
  }
}
