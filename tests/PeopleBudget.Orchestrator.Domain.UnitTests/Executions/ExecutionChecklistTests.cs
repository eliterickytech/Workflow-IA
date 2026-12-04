using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Executions;

/// <summary>
/// Checklist obrigatorio da execucao: fixos (branch, PR, comentario na ISSUE) mais um item por criterio
/// de aceite; sem criterios, os passos do agente. So conclui com tudo marcado.
/// </summary>
public class ExecutionChecklistTests
{
  private static readonly DateTime Now = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

  private static ExecutionChecklist Create(IReadOnlyList<string>? criteria)
    => ExecutionChecklist.Create(Guid.NewGuid(), Guid.NewGuid(), "drh-1", criteria, Now);

  [Fact]
  public void ComCriterios_FixosEUmItemPorCriterioNaOrdem()
  {
    var checklist = Create(["Filtro visivel", "API devolve o campo"]);

    Assert.Equal(EChecklistCriteriaSource.Issue, checklist.CriteriaSource);
    Assert.Equal("DRH-1", checklist.Issue);
    Assert.Equal(["branch", "ac-1", "ac-2", "pull-request", "tracker-comment"], checklist.Items.Select(i => i.Id));
    Assert.Equal([true, false, false, true, true], checklist.Items.Select(i => i.IsFixed));
    Assert.False(checklist.IsComplete);
  }

  [Fact]
  public void SemCriterios_MarcadorDePassosQueNaoPodeSerMarcado()
  {
    var checklist = Create([]);

    Assert.Equal(EChecklistCriteriaSource.AgentSteps, checklist.CriteriaSource);
    Assert.Contains(checklist.Items, i => i.Id == ExecutionChecklist.AwaitingStepsItemId);
    Assert.Throws<DomainException>(() => checklist.Check(ExecutionChecklist.AwaitingStepsItemId, "feito", "agent", Now));
  }

  [Fact]
  public void IssueNaoLida_CriteriosChegamDepoisSoAntesDosPassos()
  {
    var checklist = Create(null);
    Assert.Equal(EChecklistCriteriaSource.Unresolved, checklist.CriteriaSource);

    Assert.True(checklist.AttachCriteria(["Criterio"], Now));
    Assert.Equal(["branch", "ac-1", "pull-request", "tracker-comment"], checklist.Items.Select(i => i.Id));
    Assert.False(checklist.AttachCriteria(["Outro"], Now));
  }

  [Fact]
  public void SetSteps_TrocaOsNaoMarcadosEPreservaOsMarcados()
  {
    var checklist = Create([]);
    checklist.SetSteps(["Criar endpoint", "Criar tela"], Now);
    checklist.Check("step-1", "commit abc123", "agent", Now);

    checklist.SetSteps(["Criar tela v2", "Testes"], Now);

    Assert.Equal(["branch", "step-1", "step-2", "step-3", "pull-request", "tracker-comment"], checklist.Items.Select(i => i.Id));
    Assert.DoesNotContain(checklist.Items, i => i.Kind == EChecklistItemKind.AwaitingSteps);
    Assert.Equal(EChecklistCriteriaSource.AgentSteps, checklist.CriteriaSource);
  }

  [Fact]
  public void SetSteps_ComCriteriosDaIssue_PreservaCriteriosERegistraTarefas()
  {
    var checklist = Create(["A"]);
    checklist.SetSteps(["Implementar contador", "Testar contador"], Now);
    checklist.Check("step-1", "Counter.cs e teste ContadorTests", "agent", Now);
    Assert.Equal(EChecklistCriteriaSource.Issue, checklist.CriteriaSource);
    Assert.False(checklist.Items.Single(item => item.Id == "ac-1").Checked);
    Assert.True(checklist.Items.Single(item => item.Id == "step-1").Checked);
    Assert.Contains(checklist.Pending, item => item.Id == "step-2");
    checklist.SetSteps(["Conferir exportacao"], Now);
    Assert.True(checklist.Items.Single(item => item.Id == "step-1").Checked);
    Assert.Contains(checklist.Items, item => item.Id == "ac-1");
  }

  [Fact]
  public void Check_ExigeEvidenciaEItemExistente()
  {
    var checklist = Create(["A"]);

    Assert.Throws<DomainException>(() => checklist.Check("ac-1", " ", "agent", Now));
    Assert.Throws<DomainException>(() => checklist.Check("ac-9", "x123", "agent", Now));
  }

  [Fact]
  public void Check_Idempotente_GuardaEvidenciaEQuemMarcou()
  {
    var checklist = Create(["A"]);
    var version = checklist.Version;

    var item = checklist.Check("AC-1", "teste FiltroTests verde", "agent", Now);
    checklist.Check("ac-1", "outra evidencia", "agent", Now.AddMinutes(1));

    Assert.True(item.Checked);
    Assert.Equal("teste FiltroTests verde", item.Evidence);
    Assert.Equal("agent", item.CheckedBy);
    Assert.Equal(Now, item.CheckedAt);
    Assert.Equal(version + 1, checklist.Version);
  }

  [Fact]
  public void MarkSystem_SoNosFixos()
  {
    var checklist = Create(["A"]);

    Assert.True(checklist.MarkSystem(EChecklistItemKind.PullRequest, "PR 101", Now));
    Assert.False(checklist.MarkSystem(EChecklistItemKind.PullRequest, "PR 102", Now));
    Assert.Equal("system", checklist.Items.Single(i => i.Id == "pull-request").CheckedBy);
    Assert.Throws<DomainException>(() => checklist.MarkSystem(EChecklistItemKind.Criterion, "x", Now));
  }

  [Fact]
  public void Completo_SoComTodosMarcados()
  {
    var checklist = Create(["A"]);
    checklist.MarkSystem(EChecklistItemKind.Branch, "branch DRH-1 de origin/develop", Now);
    checklist.MarkSystem(EChecklistItemKind.PullRequest, "PR 101", Now);
    checklist.MarkSystem(EChecklistItemKind.TrackerComment, "comentario 9001", Now);
    Assert.Equal(["ac-1"], checklist.Pending.Select(i => i.Id));

    checklist.Check("ac-1", "teste verde", "agent", Now);

    Assert.True(checklist.IsComplete);
    Assert.Empty(checklist.Pending);
  }

  [Fact]
  public void StageOutcomeCanBeCorrectedAndRepeatedSubmissionIsIdempotent()
  {
    var checklist = Create(["A"]);
    var run = Guid.NewGuid();
    checklist.CheckStage(4, run, "ExpertDeveloper", "branch", "Falha de acesso ao Git", false, Now, succeeded: false);
    var version = checklist.Version;
    checklist.CheckStage(4, run, "ExpertDeveloper", "branch", "Falha de acesso ao Git", false, Now.AddMinutes(1), succeeded: false);
    Assert.Equal(version, checklist.Version);
    checklist.CheckStage(4, run, "ExpertDeveloper", "branch", "Branch criada com sucesso", false, Now.AddMinutes(2));
    Assert.Equal(new[] { false, true }, checklist.StageEvidence.Select(e => e.Succeeded));
    Assert.Throws<DomainException>(() => checklist.CheckStage(4, run, "ExpertDeveloper", "mongo-review",
      "Falha nao pode ser nao aplicavel", true, Now, succeeded: false));
  }
}
