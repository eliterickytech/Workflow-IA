using PeopleBudget.Orchestrator.Application.Commands.Workflows;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Validators.Workflows;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Validators;

/// <summary>
/// Regras das rotas no save do grafo. O validador e a primeira barreira: o
/// aggregate valida de novo, mas aqui o erro volta legivel para a tela.
/// </summary>
public class SaveWorkflowGraphRoutesValidatorTests
{
  private static readonly string FirstId = Guid.NewGuid().ToString();
  private static readonly string SecondId = Guid.NewGuid().ToString();

  private static GraphStepRequest Step(
    string id, int order, List<WorkflowStepRouteDto>? routes = null, string? stepType = "Normal")
    => new(id, Guid.NewGuid().ToString(), "Agent", order, stepType, false, 30, 0, null, null, null, null, routes);

  private static WorkflowStepRouteDto Route(
    string target,
    string? field = "scope",
    string op = "Contains",
    string? value = "backend",
    bool isDefault = false)
    => new(field, op, value, target, isDefault);

  private static SaveWorkflowGraphCommand Command(params GraphStepRequest[] steps)
    => new(Guid.NewGuid().ToString(), new SaveWorkflowGraphRequest(steps.ToList()));

  private static SaveWorkflowGraphCommandValidator Validator() => new();

  [Fact]
  public void ValidRoutes_Pass()
  {
    var result = Validator().Validate(Command(
      Step(FirstId, 1, new List<WorkflowStepRouteDto> { Route(SecondId), Route(SecondId, field: null, isDefault: true) }),
      Step(SecondId, 2)));

    Assert.True(result.IsValid);
  }

  [Fact]
  public void GraphWithoutRoutes_StillPasses()
    => Assert.True(Validator().Validate(Command(Step(FirstId, 1), Step(SecondId, 2))).IsValid);

  [Fact]
  public void RouteTargetOutsideGraph_Fails()
  {
    var result = Validator().Validate(Command(
      Step(FirstId, 1, new List<WorkflowStepRouteDto> { Route(Guid.NewGuid().ToString()) }),
      Step(SecondId, 2)));

    Assert.False(result.IsValid);
    Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("rota apontando"));
  }

  [Fact]
  public void MoreThanOneDefaultRoute_Fails()
  {
    var result = Validator().Validate(Command(
      Step(FirstId, 1, new List<WorkflowStepRouteDto>
      {
        Route(SecondId, field: null, isDefault: true),
        Route(SecondId, field: null, isDefault: true)
      }),
      Step(SecondId, 2)));

    Assert.False(result.IsValid);
    Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("mais de uma rota default"));
  }

  [Fact]
  public void InvalidOperator_Fails()
  {
    var result = Validator().Validate(Command(
      Step(FirstId, 1, new List<WorkflowStepRouteDto> { Route(SecondId, op: "Aproximadamente") }),
      Step(SecondId, 2)));

    Assert.False(result.IsValid);
    Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("Operador de rota invalido"));
  }

  [Fact]
  public void NonDefaultRouteWithoutField_Fails()
  {
    var result = Validator().Validate(Command(
      Step(FirstId, 1, new List<WorkflowStepRouteDto> { Route(SecondId, field: null) }),
      Step(SecondId, 2)));

    Assert.False(result.IsValid);
    Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("exige um campo"));
  }

  [Fact]
  public void ComparingOperatorWithoutValue_Fails()
  {
    var result = Validator().Validate(Command(
      Step(FirstId, 1, new List<WorkflowStepRouteDto> { Route(SecondId, op: "Equals", value: null) }),
      Step(SecondId, 2)));

    Assert.False(result.IsValid);
    Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("exige um valor"));
  }

  [Fact]
  public void ExistsOperatorWithoutValue_Passes()
  {
    var result = Validator().Validate(Command(
      Step(FirstId, 1, new List<WorkflowStepRouteDto> { Route(SecondId, op: "Exists", value: null) }),
      Step(SecondId, 2)));

    Assert.True(result.IsValid);
  }

  [Fact]
  public void RouteTargetNotGuid_Fails()
  {
    var result = Validator().Validate(Command(
      Step(FirstId, 1, new List<WorkflowStepRouteDto> { Route("nao-e-guid") }),
      Step(SecondId, 2)));

    Assert.False(result.IsValid);
  }
}
