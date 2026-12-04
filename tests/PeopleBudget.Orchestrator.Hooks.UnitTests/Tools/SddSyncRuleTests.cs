using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Tools;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

public class SddSyncRuleTests
{
  private const string TasksTwoDeclared = """
    # Tasks - RIC-1
    ### T01 - criar endpoint
    - Aceite tecnico: 200 no GET
    ### T02 - cobrir com testes
    - Depende de: T01
    """;

  [Fact]
  public void MissingFiles_ReturnsNull()
  {
    Assert.Null(StepCompletionRule.CheckSddSync(null, "x", "expert_developer_basic"));
    Assert.Null(StepCompletionRule.CheckSddSync("x", null, "expert_developer_basic"));
  }

  [Fact]
  public void DeliveryAgent_AllTasksDoneInProgress_Ok()
  {
    var progress = "| T01 | concluido | dev | build verde |\n| T02 | concluido | dev | testes verdes |";

    var finding = StepCompletionRule.CheckSddSync(TasksTwoDeclared, progress, "expert_developer_basic");

    Assert.Equal("ok", finding!.Status);
  }

  [Fact]
  public void DeliveryAgent_PendingTaskInProgress_Fails_NamingTask()
  {
    var progress = "| T01 | concluido | dev | build verde |\n| T02 | pendente | dev | - |";

    var finding = StepCompletionRule.CheckSddSync(TasksTwoDeclared, progress, "expert_developer_basic");

    Assert.Equal("fail", finding!.Status);
    Assert.Contains(finding.Messages, m => m.Contains("T02"));
  }

  [Fact]
  public void NonDeliveryAgent_PendingTasks_StaysOk()
  {
    var progress = "| T01 | pendente | po | - |";

    var finding = StepCompletionRule.CheckSddSync(TasksTwoDeclared, progress, "product_owner_basic");

    Assert.Equal("ok", finding!.Status);
  }

  [Fact]
  public void LegacyCheckboxesInTasks_Warns_AndStillCountsDeclared()
  {
    var legacyTasks = "- [x] T01 - feito\n- [ ] T02 - pendente";
    var progress = "| T01 | concluido | dev | ok |\n| T02 | concluido | dev | ok |";

    var finding = StepCompletionRule.CheckSddSync(legacyTasks, progress, "expert_developer_basic");

    Assert.Equal("warn", finding!.Status);
    Assert.Contains(finding.Messages, m => m.Contains("legado"));
    Assert.Contains(finding.Messages, m => m.Contains("declara 2 tarefa(s)"));
  }

  [Fact]
  public void DeliveryAgent_NoDeclaredTasks_Fails()
  {
    var finding = StepCompletionRule.CheckSddSync("# Tasks vazio", "nada", "frontend_specialist_basic");

    Assert.Equal("fail", finding!.Status);
  }
}

public class WorkflowGatesToolTests
{
  private readonly IOrchestratorApi _api = Substitute.For<IOrchestratorApi>();

  private WorkflowGatesTool Tool() => new(_api);

  [Fact]
  public void MissingWorkflowArg_ReturnsUsage()
  {
    Assert.Equal(2, Tool().Run([]));
  }

  [Fact]
  public void ApiUnavailable_ReturnsFail()
  {
    _api.GetWorkflowGates("basic").Returns((IReadOnlyList<WorkflowGateInfo>?)null);

    Assert.Equal(1, Tool().Run(["--workflow", "basic"]));
  }

  [Fact]
  public void GatesFound_PrintsAndReturnsOk()
  {
    _api.GetWorkflowGates("basic").Returns(
      [new WorkflowGateInfo(1, "ProductOwner", false, "Normal"),
       new WorkflowGateInfo(3, "SystemsArchitect", true, "Normal")]);

    Assert.Equal(0, Tool().Run(["--workflow", "basic"]));
  }
}
