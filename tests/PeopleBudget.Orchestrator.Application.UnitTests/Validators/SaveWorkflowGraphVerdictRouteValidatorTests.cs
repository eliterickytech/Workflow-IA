using PeopleBudget.Orchestrator.Application.Commands.Workflows;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Validators.Workflows;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Validators;

/// <summary>
/// Regras das rotas de veredito e do teto de iteracoes no save do grafo.
/// </summary>
public class SaveWorkflowGraphVerdictRouteValidatorTests
{
  private static readonly string Target = Guid.NewGuid().ToString();
  private static readonly string Verificador = Guid.NewGuid().ToString();

  private static GraphStepRequest Step(string id, int order, List<WorkflowStepRouteDto>? routes = null)
    => new(id, Guid.NewGuid().ToString(), "Agent", order, "Normal", false, 30, 0, null, null, null, null, routes);

  private static WorkflowStepRouteDto VerdictRoute(string verdict, int maxIterations = 0)
    => new(null, "Equals", null, Target, false, verdict, maxIterations);

  private static SaveWorkflowGraphCommand Command(params GraphStepRequest[] steps)
    => new(Guid.NewGuid().ToString(), new SaveWorkflowGraphRequest(steps.ToList()));

  private static SaveWorkflowGraphCommandValidator Validator() => new();

  [Fact]
  public void VerdictRoute_WithoutFieldOrValue_Passes()
  {
    var result = Validator().Validate(Command(
      Step(Target, 1),
      Step(Verificador, 2, new List<WorkflowStepRouteDto> { VerdictRoute("AJUSTAR", 3) })));

    Assert.True(result.IsValid);
  }

  [Fact]
  public void InvalidVerdict_Fails()
  {
    var result = Validator().Validate(Command(
      Step(Target, 1),
      Step(Verificador, 2, new List<WorkflowStepRouteDto> { VerdictRoute("TALVEZ") })));

    Assert.False(result.IsValid);
    Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("Veredito de rota invalido"));
  }

  [Fact]
  public void NegativeMaxIterations_Fails()
  {
    var result = Validator().Validate(Command(
      Step(Target, 1),
      Step(Verificador, 2, new List<WorkflowStepRouteDto> { VerdictRoute("AJUSTAR", -1) })));

    Assert.False(result.IsValid);
    Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("MaxIterations"));
  }

  [Theory]
  [InlineData("ENTREGUE")]
  [InlineData("AJUSTAR")]
  [InlineData("BLOQUEADO")]
  public void KnownVerdicts_Pass(string verdict)
  {
    var result = Validator().Validate(Command(
      Step(Target, 1),
      Step(Verificador, 2, new List<WorkflowStepRouteDto> { VerdictRoute(verdict) })));

    Assert.True(result.IsValid);
  }
}
