using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Executions;

public class AgentDevelopmentPlanTests
{
  private readonly DateTime _now = DateTime.UtcNow;
  private readonly Guid _backendRun = Guid.NewGuid();
  private readonly Guid _frontendRun = Guid.NewGuid();

  private ExecutionChecklist Plans()
  {
    var checklist = ExecutionChecklist.Create(Guid.NewGuid(), Guid.NewGuid(), "DRH-808", ["Contrato backend", "Tela frontend", "Jornada compartilhada"], _now);
    checklist.InitializeAgentPlans([(4, "ExpertDeveloper"), (5, "FrontendSpecialist")], _now);
    checklist.BindAgentPlan(4, _backendRun, "backend", null, "Backend", _now);
    checklist.BindAgentPlan(5, _frontendRun, "frontend", null, "Frontend", _now);
    checklist.RequireAcceptanceApproval(_now);
    checklist.SetAgentPlan(4, _backendRun, [new("ac-1", ["Implementar contrato"]), new("ac-3", ["Expor contrato da jornada"])], null, _now);
    checklist.SetAgentPlan(5, _frontendRun, [new("ac-2", ["Implementar tela"]), new("ac-3", ["Consumir contrato na tela"])], null, _now);
    return checklist;
  }

  private void Approve(ExecutionChecklist checklist, int order, Guid run, string agent)
  {
    checklist.CheckStage(order, run, agent, "acceptance-plan", "CAs e tarefas conferidos", false, _now);
    checklist.ApproveAcceptanceScope(checklist.CurrentAcceptanceScope(order)!.Id, Guid.NewGuid(), Guid.NewGuid(), null, _now);
  }

  private void Complete(ExecutionChecklist checklist, int order)
  {
    var plan = checklist.AgentPlans.Single(p => p.StepOrder == order);
    foreach (var task in plan.Tasks) checklist.CheckAgentItem(order, plan.StepRunId, plan.AgentName, task.Id, "Teste e diff da tarefa", true, _now);
    foreach (var id in plan.CriterionIds) checklist.CheckAgentItem(order, plan.StepRunId, plan.AgentName, id, "CA comprovado nesta camada", true, _now);
  }

  [Fact]
  public void SharedCriterionRequiresBothOwners_AndBackendDiffOnlyChecksItsOwnScope()
  {
    var checklist = Plans();
    Approve(checklist, 4, _backendRun, "ExpertDeveloper");
    Approve(checklist, 5, _frontendRun, "FrontendSpecialist");
    Complete(checklist, 4);
    Assert.True(checklist.IsCriterionComplete("ac-1"));
    Assert.False(checklist.IsCriterionComplete("ac-2"));
    Assert.False(checklist.IsCriterionComplete("ac-3"));
    checklist.CheckStage(4, _backendRun, "ExpertDeveloper", "diff-check", "Somente contrato e jornada backend", false, _now);
    Assert.Throws<DomainException>(() => checklist.CheckStage(5, _frontendRun, "FrontendSpecialist", "diff-check", "Ainda sem evidencias frontend", false, _now));
    Complete(checklist, 5);
    Assert.True(checklist.IsCriterionComplete("ac-3"));
  }

  [Fact]
  public void BackendApprovalCannotAuthorizeFrontendDevelopment_OrMarkForeignCriteria()
  {
    var checklist = Plans();
    Approve(checklist, 4, _backendRun, "ExpertDeveloper");
    Assert.Throws<DomainException>(() => checklist.CheckAgentItem(5, _frontendRun, "FrontendSpecialist", "task-1", "Tentativa de pular gate", true, _now));
    Assert.Throws<DomainException>(() => checklist.CheckAgentItem(4, _backendRun, "ExpertDeveloper", "ac-2", "CA de outro repositorio", true, _now));
    Assert.Throws<DomainException>(() => checklist.CheckAgentItem(4, _backendRun, "FrontendSpecialist", "task-1", "Outro agente", true, _now));
    Assert.Throws<DomainException>(() => checklist.Check("ac-1", "Marcacao global indevida", "agent", _now));
  }

  [Fact]
  public void CriterionCannotCompleteBeforeItsTasks_AndSameTaskIdDoesNotCrossStages()
  {
    var checklist = Plans();
    Approve(checklist, 4, _backendRun, "ExpertDeveloper");
    Assert.Throws<DomainException>(() => checklist.CheckAgentItem(4, _backendRun, "ExpertDeveloper", "ac-1", "Ainda sem tarefas", true, _now));
    checklist.CheckAgentItem(4, _backendRun, "ExpertDeveloper", "task-1", "Teste backend aprovado", true, _now);
    Assert.True(checklist.IsAgentItemChecked(checklist.AgentPlans[0], "task-1"));
    Assert.False(checklist.IsAgentItemChecked(checklist.AgentPlans[1], "task-1"));
  }

  [Fact]
  public void ChangingTasksInvalidatesOldApprovalSnapshot()
  {
    var checklist = Plans();
    checklist.CheckStage(4, _backendRun, "ExpertDeveloper", "acceptance-plan", "Planejamento para aprovar", false, _now);
    var oldScope = checklist.CurrentAcceptanceScope(4)!;
    checklist.SetAgentPlan(4, _backendRun, [new("ac-1", ["Outra tarefa revisada"])], null, _now);
    Assert.Null(checklist.CurrentAcceptanceScope(4));
    Assert.Throws<DomainException>(() => checklist.ApproveAcceptanceScope(oldScope.Id, Guid.NewGuid(), Guid.NewGuid(), null, _now));
    checklist.CheckStage(4, _backendRun, "ExpertDeveloper", "acceptance-plan", "Novo planejamento", false, _now);
    Assert.Equal("Outra tarefa revisada", Assert.Single(checklist.CurrentAcceptanceScope(4)!.Criteria).Tasks![0]);
  }

  [Fact]
  public void UnregisteredOwnerKeepsGlobalCriteriaPending_AndForeignCaIsRejected()
  {
    var checklist = ExecutionChecklist.Create(Guid.NewGuid(), Guid.NewGuid(), "DRH-808", ["Somente frontend"], _now);
    checklist.InitializeAgentPlans([(4, "ExpertDeveloper"), (5, "FrontendSpecialist")], _now);
    checklist.BindAgentPlan(4, _backendRun, "backend", null, null, _now);
    Assert.Throws<DomainException>(() => checklist.SetAgentPlan(4, _backendRun, [new("ac-99", ["Inexistente"])], null, _now));
    Assert.Throws<DomainException>(() => checklist.SetAgentPlan(4, _backendRun, [], null, _now));
    Assert.False(checklist.IsCriterionComplete("ac-1"));
  }

  [Fact]
  public void NoImpactIsExplicitAndHumanApprovedWithoutInventingTasks()
  {
    var checklist = Plans();
    checklist.SetAgentPlan(4, _backendRun, [], "Contrato existente atende; alteracao somente na interface", _now);
    Approve(checklist, 4, _backendRun, "ExpertDeveloper");
    Assert.Empty(checklist.CurrentAcceptanceScope(4)!.ApprovedCriterionIds!);
    Assert.Contains("interface", checklist.CurrentAcceptanceScope(4)!.NoImpactReason);
    Assert.False(checklist.IsCriterionComplete("ac-1"));
  }
}
