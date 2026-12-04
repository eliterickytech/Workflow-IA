using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Maf;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Maf;

/// <summary>
/// Envelope de ENTRADA do grafo na retomada (RIC-227).
///
/// Ao aprovar um gate, a execucao volta para a fila e o grafo REINICIA a partir do proximo
/// passo. As rotas condicionais sao avaliadas contra o envelope de entrada — se ele nao levar
/// os campos do ultimo passo concluido, nenhuma condicao casa e o fluxo cai no caminho padrao.
///
/// Medido no teste de 04/08: o Product Owner declarou <c>aderencia_refinamento = 95</c>, acima
/// do corte de 90, e mesmo assim o fluxo abriu a mesa redonda que o atalho existia para pular.
/// Como todo passo com gate reinicia o grafo, TODA rota por valor depois de um gate estava
/// quebrada.
/// </summary>
public class ResumeCarriesFieldsTests
{
  private static Dictionary<string, IReadOnlyList<string>> Fields(string name, string value)
    => new() { [name] = new[] { value } };

  [Fact]
  public void Root_WithFields_CarriesThemForRouting()
  {
    var envelope = StepTransition.Root("saida do passo 1", null, Fields("aderencia_refinamento", "95"));

    Assert.NotNull(envelope.Fields);
    Assert.Equal("95", envelope.Fields!["aderencia_refinamento"].Single());
  }

  /// <summary>Sem campos o envelope segue valido — e o caso de quem nao declara contrato.</summary>
  [Fact]
  public void Root_WithoutFields_StaysValid()
  {
    var envelope = StepTransition.Root("saida", null);

    Assert.Null(envelope.Fields);
    Assert.True(envelope.Success);
    Assert.Equal("saida", envelope.Output);
  }

  /// <summary>O feedback de aprovacao continua chegando junto: sao coisas distintas e as duas
  /// precisam sobreviver a retomada.</summary>
  [Fact]
  public void Root_CarriesFeedbackAndFieldsTogether()
  {
    var envelope = StepTransition.Root("saida", "ajuste pedido no gate", Fields("scope", "backend"));

    Assert.Equal("ajuste pedido no gate", envelope.Feedback);
    Assert.Equal("backend", envelope.Fields!["scope"].Single());
  }
}
