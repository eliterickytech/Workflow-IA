using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Infrastructure.Workspace;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Workspace;

public class AgentPlanProjectionTests
{
  [Fact]
  public async Task EachPlanContainsOnlyItsOwnCriteriaTasksAndRepository()
  {
    var root = Directory.CreateTempSubdirectory().FullName;
    try
    {
      ExecutionChecklistItemDto Criterion(string id, string title) => new(id, "Criterion", false, title, 1, false, null, null, null);
      ExecutionChecklistItemDto TaskItem(string id, string title) => new("task-1", "Task", false, title, 2, false, null, null, null, CriterionId: id);
      StageChecklistDto Stage(int order, string agent, string repo, string ca, string title) => new(order, agent, Guid.NewGuid(), 0,
        [new("acceptance-plan", "Planejamento", false, null, null)], [Criterion(ca, title), TaskItem(ca, "Tarefa " + repo)],
        ExecutionChecklist.AgentPlanPath(order, agent), repo, PlanRegistered: true);
      var backend = Stage(4, "ExpertDeveloper", "API", "ac-1", "Contrato backend exclusivo");
      var frontend = Stage(5, "FrontendSpecialist", "UI", "ac-2", "Tela frontend exclusiva");
      var dto = new ExecutionChecklistDto(Guid.NewGuid(), "DRH-808", "Issue", false, 2, DateTime.UtcNow, [], [backend, frontend], 2);
      var workspace = new ExecutionWorkspaceInfo(root, root, root, "DRH-808", root, root, root);
      await new ExecutionChecklistPlanWriter().WriteAsync(workspace, dto, default);
      var backendText = File.ReadAllText(Path.Combine(root, backend.PlanPath!));
      Assert.Contains("Contrato backend exclusivo", backendText);
      Assert.Contains("Tarefa API", backendText);
      Assert.DoesNotContain("Tela frontend exclusiva", backendText);
      var frontendText = File.ReadAllText(Path.Combine(root, frontend.PlanPath!));
      Assert.Contains("Tela frontend exclusiva", frontendText);
      Assert.Contains("Tarefa UI", frontendText);
      Assert.DoesNotContain("Contrato backend exclusivo", frontendText);
      var index = File.ReadAllText(Path.Combine(root, "plan.md"));
      Assert.Contains(backend.PlanPath!, index);
      Assert.Contains(frontend.PlanPath!, index);
    }
    finally { Directory.Delete(root, true); }
  }
}
