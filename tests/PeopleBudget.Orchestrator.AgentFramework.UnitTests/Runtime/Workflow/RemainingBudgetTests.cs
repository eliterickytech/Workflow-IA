using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow;

/// <summary>
/// Orcamento que resta para a invocacao da CLI (RIC-257).
///
/// <para>A guarda de entrada recusa COMECAR um step acima do teto; este valor impede o step em
/// curso de estourar sozinho. Sem os dois, o limite efetivo era o teto mais o custo do step mais
/// caro — numero que ninguem sabe de antemao. Na DRHORCAMENTO-9532 entrar no step 5 com
/// US$ 17,62 de um teto de US$ 25,00 terminou em US$ 40,42, e o step 7 nunca rodou.</para>
/// </summary>
public class RemainingBudgetTests
{
  /// <summary>O caso que motivou a mudanca, com os numeros reais da execucao.</summary>
  [Fact]
  public void ComTetoEGastoParcial_DevolveOQueResta()
    => Assert.Equal(7.38m, WorkflowStepRuntimeService.RemainingBudgetOf(25m, 17.62m));

  /// <summary>Sem teto configurado nao se inventa limite: o operador nao pediu nenhum, e um
  /// teto surgido do nada interromperia execucao que hoje termina.</summary>
  [Theory]
  [InlineData(0)]
  [InlineData(-1)]
  public void SemTeto_DevolveNulo(decimal limite)
    => Assert.Null(WorkflowStepRuntimeService.RemainingBudgetOf(limite, 10m));

  /// <summary>Orcamento esgotado devolve nulo em vez de zero ou negativo. Passar zero a CLI
  /// seria "proibido gastar", e negativo nao significa nada para ela; quem barra neste ponto e
  /// a guarda de entrada, que tem a mensagem com os numeros.</summary>
  [Theory]
  [InlineData(25, 25)]
  [InlineData(25, 40.42)]
  public void OrcamentoEsgotado_DevolveNulo(decimal limite, decimal gasto)
    => Assert.Null(WorkflowStepRuntimeService.RemainingBudgetOf(limite, gasto));

  /// <summary>Execucao que ainda nao gastou nada dispoe do teto inteiro.</summary>
  [Fact]
  public void SemGasto_DevolveOTetoInteiro()
    => Assert.Equal(25m, WorkflowStepRuntimeService.RemainingBudgetOf(25m, 0m));

  /// <summary>O valor encolhe a cada etapa: e o que faz a soma das etapas nao passar do teto,
  /// em vez de cada uma poder gastar o teto todo.</summary>
  [Fact]
  public void AoLongoDasEtapas_OValorEncolhe()
    => Assert.Equal(
      [22.11m, 14.74m, 10.68m, 7.38m],
      new[] { 2.89m, 10.26m, 14.32m, 17.62m }
        .Select(gasto => WorkflowStepRuntimeService.RemainingBudgetOf(25m, gasto)!.Value)
        .ToArray());
}
