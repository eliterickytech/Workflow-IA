using PeopleBudget.Orchestrator.Application.Commands.Workflows;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Validators.Workflows;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Validators;

/// <summary>
/// Regras do Join no save do grafo: politica valida e grau de entrada minimo.
/// O grau de entrada e contado invertendo o grafo (arestas + rotas).
/// </summary>
public class SaveWorkflowGraphJoinValidatorTests
{
  private static readonly string A = Guid.NewGuid().ToString();
  private static readonly string B = Guid.NewGuid().ToString();
  private static readonly string Join = Guid.NewGuid().ToString();

  private static GraphStepRequest Step(
    string id, int order, string? stepType = "Normal", string? onSuccess = null, string? joinPolicy = null)
    => new(id, Guid.NewGuid().ToString(), "Agent", order, stepType, false, 30, 0, null, null, onSuccess, null, null, joinPolicy);

  private static SaveWorkflowGraphCommand Command(params GraphStepRequest[] steps)
    => new(Guid.NewGuid().ToString(), new SaveWorkflowGraphRequest(steps.ToList()));

  private static SaveWorkflowGraphCommandValidator Validator() => new();

  [Fact]
  public void JoinWithTwoInbound_Passes()
  {
    var result = Validator().Validate(Command(
      Step(A, 1, onSuccess: Join),
      Step(B, 2, onSuccess: Join),
      Step(Join, 3, "Join", joinPolicy: "AllOf")));

    Assert.True(result.IsValid);
  }

  /// <summary>Join e no de decisao sem agente: o builder nao pede agente pra ele,
  /// entao o validador nao pode exigir AgentId nesse tipo.</summary>
  [Fact]
  public void JoinWithoutAgent_Passes()
  {
    var join = new GraphStepRequest(Join, "", null, 3, "Join", false, 30, 0, null, null, null, null, null, "AllOf");
    var result = Validator().Validate(Command(
      Step(A, 1, onSuccess: Join),
      Step(B, 2, onSuccess: Join),
      join));

    Assert.True(result.IsValid);
  }

  [Fact]
  public void NormalWithoutAgent_Fails()
  {
    var normal = new GraphStepRequest(A, "", null, 1, "Normal", false, 30, 0, null, null, null, null, null, null);
    var result = Validator().Validate(Command(normal));

    Assert.False(result.IsValid);
    Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("AgentId"));
  }

  [Fact]
  public void JoinWithOneInbound_Fails()
  {
    var result = Validator().Validate(Command(
      Step(A, 1, onSuccess: Join),
      Step(Join, 2, "Join", joinPolicy: "AllOf")));

    Assert.False(result.IsValid);
    Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("duas arestas de entrada"));
  }

  [Fact]
  public void InvalidJoinPolicy_Fails()
  {
    var result = Validator().Validate(Command(
      Step(A, 1, onSuccess: Join),
      Step(B, 2, onSuccess: Join),
      Step(Join, 3, "Join", joinPolicy: "Talvez")));

    Assert.False(result.IsValid);
    Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("JoinPolicy invalida"));
  }

  [Fact]
  public void JoinWithoutPolicy_Passes()
  {
    var result = Validator().Validate(Command(
      Step(A, 1, onSuccess: Join),
      Step(B, 2, onSuccess: Join),
      Step(Join, 3, "Join")));

    Assert.True(result.IsValid);
  }

  [Fact]
  public void JoinType_IsAcceptedStepType()
  {
    var result = Validator().Validate(Command(
      Step(A, 1, onSuccess: Join),
      Step(B, 2, onSuccess: Join),
      Step(Join, 3, "Join", joinPolicy: "AnyOf")));

    Assert.DoesNotContain(result.Errors, e => e.ErrorMessage.Contains("StepType invalido"));
  }
}
