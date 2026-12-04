using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Maf;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Maf;

/// <summary>
/// O roteamento das arestas compiladas por MafWorkflowDefinitionBuilder continua
/// sendo `t => t.Success` / `t => !t.Success`. Estes testes fixam que os campos
/// novos do envelope sao carga util e NAO interferem nessa decisao: veredito e
/// feedback viajam junto, mas quem roteia segue sendo Success.
/// </summary>
public class StepTransitionEnvelopeTests
{
  private static bool RoutesToSuccessBranch(StepTransition transition) => transition.Success;

  private static bool RoutesToFailureBranch(StepTransition transition) => !transition.Success;

  [Fact]
  public void Root_HasNoOriginAndRoutesToSuccessBranch()
  {
    var transition = StepTransition.Root("previous");

    Assert.Null(transition.FromStepId);
    Assert.True(RoutesToSuccessBranch(transition));
    Assert.Equal("previous", transition.Output);
  }

  [Fact]
  public void EmptyEnvelope_DefaultsToNoVerdictNoFieldsNoFeedback()
  {
    var transition = new StepTransition(true, "out");

    Assert.Equal(EStepVerdict.None, transition.Verdict);
    Assert.Null(transition.Fields);
    Assert.Null(transition.Feedback);
    Assert.Null(transition.FromStepId);
  }

  [Theory]
  [InlineData(EStepVerdict.None)]
  [InlineData(EStepVerdict.Delivered)]
  [InlineData(EStepVerdict.Adjust)]
  [InlineData(EStepVerdict.Blocked)]
  public void EnvelopeWithVerdict_DoesNotChangeEdgeRouting(EStepVerdict verdict)
  {
    var success = new StepTransition(true, "out", verdict);
    var failure = new StepTransition(false, "out", verdict);

    Assert.True(RoutesToSuccessBranch(success));
    Assert.False(RoutesToFailureBranch(success));
    Assert.True(RoutesToFailureBranch(failure));
    Assert.False(RoutesToSuccessBranch(failure));
  }

  [Fact]
  public void EnvelopeWithFeedbackAndOrigin_PreservesPayloadAcrossTheEdge()
  {
    var origin = Guid.NewGuid();
    var transition = new StepTransition(
      false,
      "previous-output",
      EStepVerdict.Adjust,
      new Dictionary<string, IReadOnlyList<string>> { ["scope"] = new[] { "backend" } },
      "faltou tratar o caso vazio",
      origin);

    Assert.True(RoutesToFailureBranch(transition));
    Assert.Equal("faltou tratar o caso vazio", transition.Feedback);
    Assert.Equal(origin, transition.FromStepId);
    Assert.Equal(new[] { "backend" }, transition.Fields!["scope"]);
  }

  /// <summary>WorkflowHalt continua sendo o sinal terminal, distinto do
  /// envelope, mas carrega o que estava em transito para diagnostico.</summary>
  [Fact]
  public void WorkflowHalt_CarriesTransitionForDiagnostics()
  {
    var transition = new StepTransition(false, "out", Feedback: "boom");

    var halt = new WorkflowHalt(true, "boom", false, transition);

    Assert.True(halt.Failed);
    Assert.False(halt.AwaitingApproval);
    Assert.Equal("boom", halt.Transition!.Feedback);
  }

  [Fact]
  public void WorkflowHalt_WithoutTransition_StaysBackwardCompatible()
  {
    var halt = new WorkflowHalt(false, null, AwaitingApproval: true);

    Assert.Null(halt.Transition);
    Assert.True(halt.AwaitingApproval);
  }
}
