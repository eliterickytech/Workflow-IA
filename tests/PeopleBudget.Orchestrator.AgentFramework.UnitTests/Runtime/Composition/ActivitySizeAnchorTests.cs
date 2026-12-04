using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Enums;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Composition;

/// <summary>
/// Ancora de tamanho no WORKFLOW CONTEXT (RIC-227, Frente 4).
///
/// O `estimate` existia no cadastro, vinha do tracker e morria ali: nenhum agente sabia se
/// estava diante de um rename de uma palavra ou de um epico, e todos escreviam no mesmo nivel
/// de profundidade. Em 03/08 uma atividade de estimate 1 consumiu 1h59 e uma mesa redonda de
/// quatro especialistas para produzir 26 linhas de codigo.
/// </summary>
public class ActivitySizeAnchorTests
{
  private static (WorkflowAggregate Workflow, Domain.Aggregates.Workflow.WorkflowStep Step) Arrange()
  {
    var workflow = WorkflowAggregate.Create(
      "sdd-simple", "d", EWorkflowType.Simple, EWorkflowContext.Backend, Guid.NewGuid());
    workflow.AddStep(new Domain.ValueObjects.AgentId(Guid.NewGuid()), "ProductOwner", 1);
    return (workflow, workflow.Steps.Single());
  }

  [Fact]
  public void Build_WithEstimate_AnnouncesSizeAndProportionality()
  {
    var (workflow, step) = Arrange();

    var section = PromptSections.BuildWorkflowContextSection(workflow, step, "Sprint 8", "DRH-1 - t", 1m);

    Assert.Contains("Tamanho estimado: 1", section);
    Assert.Contains("profundidade", section);
  }

  /// <summary>Inteiro nao vira "1,00" nem "1.00" — o numero aparece como o operador o vê no
  /// tracker, e a formatacao nao pode depender da cultura da maquina.</summary>
  [Theory]
  [InlineData(1, "1")]
  [InlineData(13, "13")]
  public void Build_WithIntegerEstimate_KeepsPlainNumber(int estimate, string expected)
  {
    var (workflow, step) = Arrange();

    var section = PromptSections.BuildWorkflowContextSection(workflow, step, "s", "a", estimate);

    Assert.Contains($"Tamanho estimado: {expected}", section);
  }

  [Fact]
  public void Build_WithFractionalEstimate_KeepsInvariantSeparator()
  {
    var (workflow, step) = Arrange();

    var section = PromptSections.BuildWorkflowContextSection(workflow, step, "s", "a", 2.5m);

    Assert.Contains("Tamanho estimado: 2.5", section);
  }

  /// <summary>
  /// Sem estimativa o agente e AVISADO de que esta sem ancora. Omitir a linha faria ele supor
  /// que a atividade e pequena — que e exatamente o erro que a ancora existe para evitar.
  /// </summary>
  [Theory]
  [InlineData(null)]
  [InlineData(0)]
  [InlineData(-1)]
  public void Build_WithoutUsableEstimate_SaysThereIsNoAnchor(int? estimate)
  {
    var (workflow, step) = Arrange();

    var section = PromptSections.BuildWorkflowContextSection(
      workflow, step, "s", "a", estimate is null ? null : estimate.Value);

    Assert.Contains("sem estimativa no cadastro", section);
    Assert.DoesNotContain("Tamanho estimado:", section);
  }
}
