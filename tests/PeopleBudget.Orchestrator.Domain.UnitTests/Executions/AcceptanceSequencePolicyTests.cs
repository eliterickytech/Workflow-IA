using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Executions;

public sealed class AcceptanceSequencePolicyTests
{
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void DomainWriteCannotBypassPendingCriteriaWithEitherOutcome(bool succeeded)
  {
    var now = DateTime.UtcNow;
    var checklist = ExecutionChecklist.Create(Guid.NewGuid(), Guid.NewGuid(), "DRH-1", ["CA-01: repetir exportacao"], now);
    var run = Guid.NewGuid();
    var version = checklist.Version;
    Assert.Throws<DomainException>(() => checklist.CheckStage(4, run, "ExpertDeveloper", "diff-check",
      "Criterio ainda pendente", false, now, succeeded));
    Assert.Equal(version, checklist.Version);
    Assert.Empty(checklist.StageEvidence);
    checklist.Check("ac-1", "Exportacao repetida e contagem atual verificadas", "agent", now);
    checklist.CheckStage(4, run, "ExpertDeveloper", "diff-check", "Diff conferido apos criterios atendidos", false, now, succeeded);
    Assert.Equal(succeeded, Assert.Single(checklist.StageEvidence).Succeeded);
  }
}
