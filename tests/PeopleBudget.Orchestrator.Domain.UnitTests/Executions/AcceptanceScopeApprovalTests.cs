using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Executions;

public sealed class AcceptanceScopeApprovalTests
{
  private static ExecutionChecklist PartialPlan()
  {
    var now = DateTime.UtcNow;
    var checklist = ExecutionChecklist.Create(Guid.NewGuid(), Guid.NewGuid(), "DRH-1", Enumerable.Range(1, 5).Select(i => $"CA-0{i}: criterio {i}").ToList(), now);
    for (var i = 2; i <= 5; i++) checklist.Check($"ac-{i}", "Implementado com evidencia verificavel", "agent", now);
    checklist.RequireAcceptanceApproval(now);
    checklist.CheckStage(4, Guid.NewGuid(), "ExpertDeveloper", "acceptance-plan", "Plano com cinco CAs conferido", false, now);
    return checklist;
  }

  [Fact]
  public void HumanCanApproveFourWithoutMarkingTheFifthAndDiffOnlyRequiresApprovedCriteria()
  {
    var checklist = PartialPlan();
    var scope = checklist.CurrentAcceptanceScope()!;
    var actor = Guid.NewGuid();
    var gate = Guid.NewGuid();
    Assert.Throws<DomainException>(() => checklist.CheckStage(4, scope.StepRunId, "ExpertDeveloper", "diff-check", "Conferir diff", false, DateTime.UtcNow));
    checklist.ApproveAcceptanceScope(scope.Id, gate, actor, ["ac-2", "ac-3", "ac-4", "ac-5"], DateTime.UtcNow);
    checklist.CheckStage(4, scope.StepRunId, "ExpertDeveloper", "diff-check", "Quatro CAs aprovados conferidos no diff", false, DateTime.UtcNow);
    Assert.False(checklist.Items.Single(i => i.Id == "ac-1").Checked);
    Assert.False(checklist.IsCriterionInApprovedScope("ac-1"));
    Assert.Equal(actor, checklist.CurrentAcceptanceScope()!.ApprovedBy);
    Assert.Equal(gate, checklist.CurrentAcceptanceScope()!.GateId);
    Assert.Throws<DomainException>(() => checklist.Check("ac-1", "Agente tenta ampliar o escopo", "agent", DateTime.UtcNow));
  }

  [Fact]
  public void ApprovalRequiresHumanIdentityValidSelectionAndCurrentPlan()
  {
    var checklist = PartialPlan();
    var scope = checklist.CurrentAcceptanceScope()!;
    Assert.Throws<DomainException>(() => checklist.ApproveAcceptanceScope(scope.Id, Guid.NewGuid(), Guid.Empty, null, DateTime.UtcNow));
    Assert.Throws<DomainException>(() => checklist.ApproveAcceptanceScope(scope.Id, Guid.NewGuid(), Guid.NewGuid(), [], DateTime.UtcNow));
    Assert.Throws<DomainException>(() => checklist.ApproveAcceptanceScope(scope.Id, Guid.NewGuid(), Guid.NewGuid(), ["ac-99"], DateTime.UtcNow));
    Assert.Throws<DomainException>(() => checklist.ApproveAcceptanceScope(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, DateTime.UtcNow));
    Assert.Null(checklist.CurrentAcceptanceScope()!.ApprovedAt);
  }

  [Fact]
  public void ApprovingAllFiveStillRequiresImplementingTheMissingCriterion()
  {
    var checklist = PartialPlan();
    var scope = checklist.CurrentAcceptanceScope()!;
    checklist.ApproveAcceptanceScope(scope.Id, Guid.NewGuid(), Guid.NewGuid(), scope.Criteria.Select(c => c.Id).ToList(), DateTime.UtcNow);
    Assert.Throws<DomainException>(() => checklist.CheckStage(4, scope.StepRunId, "ExpertDeveloper", "diff-check", "Conferir diff", false, DateTime.UtcNow));
    checklist.Check("ac-1", "Criterio concluido com evidencia real", "agent", DateTime.UtcNow);
    checklist.CheckStage(4, scope.StepRunId, "ExpertDeveloper", "diff-check", "Cinco criterios conferidos no diff", false, DateTime.UtcNow);
  }

  [Fact]
  public void DefaultSelectionRecordsTheFourImplementedCriteriaAndReapplyIsIdempotent()
  {
    var checklist = PartialPlan();
    var scope = checklist.CurrentAcceptanceScope()!;
    var gate = Guid.NewGuid();
    var actor = Guid.NewGuid();
    checklist.ApproveAcceptanceScope(scope.Id, gate, actor, null, DateTime.UtcNow);
    var version = checklist.Version;
    checklist.ApproveAcceptanceScope(scope.Id, gate, actor, null, DateTime.UtcNow);
    Assert.Equal(version, checklist.Version);
    Assert.Equal(4, checklist.CurrentAcceptanceScope()!.ApprovedCriterionIds!.Count);
    Assert.Throws<DomainException>(() => checklist.ApproveAcceptanceScope(scope.Id, gate, Guid.NewGuid(), ["ac-1"], DateTime.UtcNow));
  }
}
