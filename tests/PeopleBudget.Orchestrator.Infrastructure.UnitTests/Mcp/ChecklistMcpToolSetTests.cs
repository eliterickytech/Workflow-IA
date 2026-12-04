using System.Text.Json;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Mcp;

/// <summary>
/// Tools do checklist obrigatorio da execucao: leitura, passos do agente (array JSON, texto com array ou
/// uma linha por passo) e marcacao com evidencia, sempre como agente.
/// </summary>
public class ChecklistMcpToolSetTests
{
  private readonly IExecutionChecklistService _service = Substitute.For<IExecutionChecklistService>();
  private readonly Guid _execution = Guid.NewGuid();

  private ChecklistMcpToolSet Tools() => new(_service);

  private static ExecutionChecklistDto Dto(Guid id) => new(id, "DRH-1", "Issue", false, 1, DateTime.UtcNow, []);

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public async Task Check_RecordsExplicitStageOutcome(bool succeeded)
  {
    var run = Guid.NewGuid();
    _service.CheckStageAsync(_execution, 4, run, "branch", "Resultado verificado", false, Arg.Any<CancellationToken>(), succeeded)
      .Returns(Dto(_execution));
    await Tools().InvokeAsync("checklist_check", new Dictionary<string, object>
    {
      ["executionId"] = _execution.ToString(), ["stepOrder"] = 4, ["stepRunId"] = run.ToString(),
      ["itemId"] = "branch", ["evidence"] = "Resultado verificado", ["succeeded"] = succeeded,
    });
    await _service.Received(1).CheckStageAsync(_execution, 4, run, "branch", "Resultado verificado", false, Arg.Any<CancellationToken>(), succeeded);
  }

  [Theory]
  [InlineData("false")]
  [InlineData("invalid")]
  public async Task NegativeOrInvalidOutcomeCannotMarkLegacyItemAsSuccessful(string succeeded)
  {
    await Assert.ThrowsAsync<ArgumentException>(() => Tools().InvokeAsync("checklist_check", new Dictionary<string, object>
    {
      ["executionId"] = _execution.ToString(), ["itemId"] = "ac-1", ["evidence"] = "Falha verificada", ["succeeded"] = succeeded,
    }));
    await _service.DidNotReceiveWithAnyArgs().CheckAsync(default, default!, default!, default, default);
  }

  [Fact]
  public void DeclaraAsTresTools()
    => Assert.Equal(["checklist_get", "checklist_set_steps", "checklist_check"], Tools().Tools.Select(t => t.Name));

  [Fact]
  public async Task Check_MarcaComoAgente()
  {
    _service.CheckAsync(_execution, "ac-1", "teste verde", "agent", Arg.Any<CancellationToken>()).Returns(Dto(_execution));

    var output = await Tools().InvokeAsync("checklist_check", new Dictionary<string, object>
    {
      ["executionId"] = _execution.ToString(), ["itemId"] = "ac-1", ["evidence"] = "teste verde",
    });

    Assert.Contains("DRH-1", output);
    await _service.Received(1).CheckAsync(_execution, "ac-1", "teste verde", "agent", Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Get_SemChecklist_DevolveNaoAplicavel()
  {
    _service.EnsureAsync(_execution, Arg.Any<CancellationToken>()).Returns((ExecutionChecklistDto?)null);

    var output = await Tools().InvokeAsync("checklist_get", new Dictionary<string, object> { ["executionId"] = _execution.ToString() });

    Assert.Contains("not-applicable", output);
  }

  [Fact]
  public async Task SetSteps_ArrayJson()
  {
    using var doc = JsonDocument.Parse("""["Endpoint","Tela"]""");
    _service.SetStepsAsync(_execution, Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>()).Returns(Dto(_execution));

    await Tools().InvokeAsync("checklist_set_steps", new Dictionary<string, object>
    {
      ["executionId"] = _execution.ToString(), ["steps"] = doc.RootElement.Clone(),
    });

    await _service.Received(1).SetStepsAsync(_execution,
      Arg.Is<IReadOnlyList<string>>(s => s.SequenceEqual(new[] { "Endpoint", "Tela" })), Arg.Any<CancellationToken>());
  }

  [Theory]
  [InlineData("""["Endpoint","Tela"]""")]
  [InlineData("- Endpoint\n- Tela")]
  public void Steps_AceitaTextoComArrayOuLinhas(string text)
    => Assert.Equal(["Endpoint", "Tela"], ChecklistMcpToolSet.Steps(new Dictionary<string, object> { ["steps"] = text }));

  [Fact]
  public async Task ExecutionIdInvalido_Recusa()
    => await Assert.ThrowsAsync<ArgumentException>(() => Tools().InvokeAsync("checklist_get",
      new Dictionary<string, object> { ["executionId"] = "nao-e-guid" }));
}
