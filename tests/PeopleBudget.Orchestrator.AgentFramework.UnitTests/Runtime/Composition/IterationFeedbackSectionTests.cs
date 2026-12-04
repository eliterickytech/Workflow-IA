using PeopleBudget.Orchestrator.Application.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Composition;

/// <summary>
/// A secao de feedback de iteracao e o que faz a reexecucao produzir saida
/// diferente: sem ela no prompt, o agente repete a entrega anterior.
/// </summary>
public class IterationFeedbackSectionTests
{
  [Fact]
  public void Build_WithFeedback_IncludesItUnderHeader()
  {
    var section = PromptSections.BuildIterationFeedbackSection("faltou tratar o caso vazio");

    Assert.Contains("=== OBSERVACAO DE QUEM APROVOU O PASSO ANTERIOR ===", section);
    Assert.Contains("faltou tratar o caso vazio", section);
  }

  /// <summary>
  /// O titulo NAO pode afirmar rejeicao (RIC-234). O mesmo campo carrega o comentario de quem
  /// APROVOU: em 10/08/2026 o texto "Aprovado automaticamente a pedido do usuario" chegou ao
  /// agente sob "A entrega anterior nao foi aceita. Corrija o que segue antes de reentregar" —
  /// aprovacao e rejeicao no mesmo prompt, dizendo o contrario uma da outra.
  /// </summary>
  [Fact]
  public void Build_ComComentarioDeAprovacao_NaoDeveAfirmarQueFoiRejeitado()
  {
    var section = PromptSections.BuildIterationFeedbackSection(
      "Aprovado automaticamente a pedido do usuario.");

    Assert.DoesNotContain("nao foi aceita", section);
    Assert.Contains("Aprovado automaticamente", section);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void Build_WithoutFeedback_IsEmpty(string? feedback)
    => Assert.Equal(string.Empty, PromptSections.BuildIterationFeedbackSection(feedback));
}
