using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Infrastructure.Workspace;
using MongoDB.Bson;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Mcp;

/// <summary>Reproduz 4/5 CAs pela tool real, servico, persistencia Mongo e plan.md.</summary>
[Collection("mongo")]
public sealed class AcceptanceSequenceTests(MongoFixture fixture)
{
  [Theory]
  [InlineData("diff-check", false)]
  [InlineData("diff-check", true)]
  [InlineData("mongo-review", false)]
  [InlineData("mongo-review", true)]
  [InlineData("pull-request", false)]
  [InlineData("pull-request", true)]
  [InlineData("tracker-comment", false)]
  [InlineData("tracker-comment", true)]
  public async Task PendingCaKeepsLaterItemsPendingWithoutPersistingOrChangingPlan(string itemId, bool succeeded)
  {
    fixture.Reset<BsonDocument>(MongoExecutionChecklistRepository.CollectionName);
    var execution = WorkflowExecution.RegisterTracking(WorkflowId.CreateNew(), Guid.NewGuid(), "DRH-1 - Exportacao", "basic", DateTime.UtcNow,
      ownerUserId: Guid.NewGuid().ToString());
    var workflow = Workflow.Create("Backend", "", EWorkflowType.Simple, EWorkflowContext.Backend, Guid.NewGuid());
    workflow.AddStep(AgentId.CreateNew(), "ExpertDeveloper", 4);
    execution.SnapshotPlan(workflow.Steps);
    var run = execution.StartStepRun(null, "ExpertDeveloper", 4);
    var executions = Substitute.For<IWorkflowExecutionRepository>();
    executions.GetByIdAsync(execution.Id, Arg.Any<CancellationToken>()).Returns(execution);
    var jira = Substitute.For<IJiraIssueReader>();
    jira.GetIssueAsync(execution.OwnerUserId!, "DRH-1", Arg.Any<CancellationToken>()).Returns(
      new JiraIssueContext("DRH-1", "Exportacao", null, null, "h2. Criterios de aceite\n"
        + string.Join("\n", Enumerable.Range(1, 5).Select(i => $"* CA-0{i}: criterio {i}")), []));
    var output = Path.Combine(Path.GetTempPath(), $"ca-sequence-{Guid.NewGuid():N}");
    Directory.CreateDirectory(output);
    var plan = Path.Combine(output, "plan.md");
    execution.SetWorkspace(new(output, output, output, "DRH-1", output, output, DeliverablesPath: output));
    var repository = new MongoExecutionChecklistRepository(fixture.Database);
    var service = new ExecutionChecklistService(repository, executions, jira, planWriter: new ExecutionChecklistPlanWriter());
    var tool = new ChecklistMcpToolSet(service);
    try
    {
      await File.WriteAllTextAsync(plan, "# Plano tecnico\n\nPreservar este conteudo.\n");
      await service.CheckStageAsync(execution.Id, 4, run.Id, "acceptance-plan", "Cinco criterios definidos no plano atual", false);
      for (var i = 2; i <= 5; i++)
        await tool.InvokeAsync(ChecklistMcpToolSet.Check, new Dictionary<string, object>
        { ["executionId"] = execution.Id.ToString(), ["itemId"] = $"ac-{i}", ["evidence"] = $"CA-0{i} implementado e testado no diff" });
      var before = (await repository.GetByExecutionAsync(execution.Id))!;
      var planBefore = await File.ReadAllTextAsync(plan);
      var error = await Assert.ThrowsAsync<DomainException>(() => tool.InvokeAsync(ChecklistMcpToolSet.Check, new Dictionary<string, object>
      {
        ["executionId"] = execution.Id.ToString(), ["itemId"] = itemId, ["stepOrder"] = 4,
        ["stepRunId"] = run.Id.ToString(), ["succeeded"] = succeeded, ["evidence"] = "Diff conferido, mas CA-01 integrado ainda pendente"
      }));
      Assert.Contains("[ac-1] CA-01", error.Message);
      Assert.Contains("Pending", error.Message);
      var after = (await repository.GetByExecutionAsync(execution.Id))!;
      Assert.Equal(before.Version, after.Version);
      Assert.DoesNotContain(after.StageEvidence, proof => proof.ItemId == itemId);
      Assert.False(after.Items.Single(i => i.Id == "ac-1").Checked);
      Assert.Equal(planBefore, await File.ReadAllTextAsync(plan));
      var dto = (await service.EnsureAsync(execution.Id))!;
      Assert.Equal("Pending", dto.Stages![0].Items.Single(i => i.Id == itemId).Status);
      Assert.Equal(4, dto.Items.Count(i => i.Kind == "Criterion" && i.Checked));
      await tool.InvokeAsync(ChecklistMcpToolSet.Check, new Dictionary<string, object>
      { ["executionId"] = execution.Id.ToString(), ["itemId"] = "ac-1", ["evidence"] = "CA-01 exportacoes repetidas e contagem real atual comprovadas" });
      await tool.InvokeAsync(ChecklistMcpToolSet.Check, new Dictionary<string, object>
      {
        ["executionId"] = execution.Id.ToString(), ["itemId"] = "diff-check", ["stepOrder"] = 4,
        ["stepRunId"] = run.Id.ToString(), ["succeeded"] = true, ["evidence"] = "Todos os criterios comprovados no diff atual"
      });
      var final = (await service.EnsureAsync(execution.Id))!;
      Assert.True(final.Stages![0].Items.Single(i => i.Id == "diff-check").Checked);
      Assert.All(final.Items.Where(i => i.Kind == "Criterion"), item => Assert.True(item.Checked));
      Assert.Contains("Preservar este conteudo.", await File.ReadAllTextAsync(plan));
      Assert.Single(execution.StepRuns);
      Assert.Equal(run.Id, final.Stages[0].StepRunId);
    }
    finally { Directory.Delete(output, recursive: true); }
  }
}
